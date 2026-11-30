using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>
/// Escucha por UDP (puerto 5005) el JSON que envían los ESP32 en un hilo de fondo
/// y entrega las lecturas al hilo principal. Cada lectura trae un "id" (por ejemplo
/// "esp32-01"); la tabla "asignaciones" dice a qué planta (SoilMonitor) va cada id.
/// También envía eventos {"evento":"regar"} al ESP32 de una planta (puerto 5006).
/// </summary>
public class UdpReceiver : MonoBehaviour
{
    [Serializable]
    public class Asignacion
    {
        public string idEsp32 = "esp32-01";
        public SoilMonitor monitor;
    }

    [Tooltip("Puerto donde llegan los datos de los ESP32")]
    public int puertoEscucha = 5005;
    [Tooltip("Puerto donde los ESP32 reciben eventos")]
    public int puertoEventos = 5006;
    [Tooltip("IP fija del ESP32 si se conoce. Vacío = usar la IP de la que llegan sus datos o broadcast")]
    public string ipEsp32 = "";

    [Tooltip("Qué ESP32 (por su id) corresponde a cada planta")]
    public Asignacion[] asignaciones;
    [Tooltip("Planta que recibe los datos si no hay tabla de asignaciones")]
    public SoilMonitor monitor;

    public int PaquetesRecibidos { get; private set; }

    UdpClient cliente;
    Thread hilo;
    volatile bool corriendo;
    readonly ConcurrentQueue<(string texto, IPEndPoint remitente)> cola = new ConcurrentQueue<(string, IPEndPoint)>();

    float inicio;
    readonly Dictionary<SoilMonitor, float> ultimoPorPlanta = new Dictionary<SoilMonitor, float>();
    readonly Dictionary<SoilMonitor, IPEndPoint> remitentePorPlanta = new Dictionary<SoilMonitor, IPEndPoint>();
    readonly HashSet<string> idsDesconocidos = new HashSet<string>();
    IPEndPoint ultimoRemitente;

    /// <summary>
    /// Segundos desde el último paquete para esa planta. Si aún no llegó ninguno, cuenta desde
    /// el arranque (así se espera un poco antes de pasar al simulador local).
    /// </summary>
    public float SegundosSinDatosPara(SoilMonitor m) =>
        Time.realtimeSinceStartup - (m != null && ultimoPorPlanta.TryGetValue(m, out float t) ? t : inicio);

    void OnEnable()
    {
        inicio = Time.realtimeSinceStartup;
        try
        {
            cliente = new UdpClient();
            cliente.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            cliente.Client.Bind(new IPEndPoint(IPAddress.Any, puertoEscucha));
            cliente.EnableBroadcast = true;

            corriendo = true;
            hilo = new Thread(BucleRecepcion) { IsBackground = true, Name = "UdpReceiver" };
            hilo.Start();
            Debug.Log($"[UDP] Escuchando datos de los ESP32 en el puerto {puertoEscucha}");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[UDP] No se pudo abrir el puerto {puertoEscucha}: {e.Message}");
        }
    }

    void OnDisable()
    {
        corriendo = false;
        try { cliente?.Close(); } catch { }
        if (hilo != null && hilo.IsAlive) hilo.Join(500);
        cliente = null;
        hilo = null;
    }

    // Hilo de fondo: solo encola el texto recibido; el análisis se hace en Update()
    void BucleRecepcion()
    {
        var remoto = new IPEndPoint(IPAddress.Any, 0);
        while (corriendo)
        {
            try
            {
                byte[] datos = cliente.Receive(ref remoto);
                cola.Enqueue((Encoding.UTF8.GetString(datos), new IPEndPoint(remoto.Address, remoto.Port)));
            }
            catch (SocketException) { if (!corriendo) break; }
            catch (ObjectDisposedException) { break; }
            catch (Exception e) { Debug.LogWarning($"[UDP] Error al recibir: {e.Message}"); }
        }
    }

    void Update()
    {
        int procesados = 0;
        while (procesados++ < 50 && cola.TryDequeue(out var paquete))
        {
            SoilData lectura;
            try { lectura = JsonUtility.FromJson<SoilData>(paquete.texto); }
            catch (Exception e)
            {
                Debug.LogWarning($"[UDP] JSON no válido: {e.Message}\n{paquete.texto}");
                continue;
            }
            if (lectura == null) continue;

            var destino = PlantaPara(lectura.id);
            if (destino == null)
            {
                if (idsDesconocidos.Add(lectura.id ?? "(sin id)"))
                    Debug.LogWarning($"[UDP] Llegan datos de '{lectura.id}', pero no está asignado a ninguna planta (UdpReceiver > Asignaciones)");
                continue;
            }

            ultimoPorPlanta[destino] = Time.realtimeSinceStartup;
            remitentePorPlanta[destino] = paquete.remitente;
            ultimoRemitente = paquete.remitente;
            PaquetesRecibidos++;
            destino.Publicar(lectura, $"ESP32 por UDP ({lectura.id})", OrigenDatos.Esp32);
        }
    }

    SoilMonitor PlantaPara(string id)
    {
        if (asignaciones == null || asignaciones.Length == 0) return monitor;
        foreach (var a in asignaciones)
            if (a != null && a.monitor != null && string.Equals(a.idEsp32, id, StringComparison.OrdinalIgnoreCase)) return a.monitor;
        return null;
    }

    /// <summary>
    /// Envía {"evento":"..."} al ESP32 de esa planta (a la IP de la que llegan sus datos),
    /// o por broadcast si aún no se conoce.
    /// </summary>
    public void EnviarEvento(EventoSuelo ev, SoilMonitor planta = null)
    {
        if (cliente == null) return;
        IPEndPoint destino;
        if (!string.IsNullOrWhiteSpace(ipEsp32) && IPAddress.TryParse(ipEsp32, out var ip))
            destino = new IPEndPoint(ip, puertoEventos);
        else if (planta != null && remitentePorPlanta.TryGetValue(planta, out var r))
            destino = new IPEndPoint(r.Address, puertoEventos);
        else if (planta == null && ultimoRemitente != null)
            destino = new IPEndPoint(ultimoRemitente.Address, puertoEventos);
        else
            destino = new IPEndPoint(IPAddress.Broadcast, puertoEventos);

        string json = JsonUtility.ToJson(new EventoUdp { evento = SoilModel.Nombre(ev) });
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        try
        {
            cliente.Send(bytes, bytes.Length, destino);
            Debug.Log($"[UDP] Evento enviado a {destino}: {json}");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[UDP] No se pudo enviar el evento: {e.Message}");
        }
    }
}
