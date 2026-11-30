using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pantalla de la tablet 3D de la escena: un Canvas en el mundo (World Space) pegado
/// a la pantalla de la tablet. Construye toda la interfaz por código al arrancar:
///   - pestañas Planta 1 / 2 / 3 (con un punto de color según su estado)
///   - franja superior con el estado del suelo de la planta elegida (mismo color y texto
///     que SoilColor) e indicador de conexión
///   - 7 tarjetas (nombre, valor grande, medidor con bandas bajo/ideal/alto,
///     estado verde/amarillo/rojo y gráfica de las últimas ~60 lecturas)
///   - lista de alertas
///   - 4 botones de eventos
/// </summary>
public class PantallaTablet : MonoBehaviour
{
    [Tooltip("Las plantas (macetas) de la escena")]
    public Estacion[] estaciones;
    public UdpReceiver receptor;
    public GestorPlantas gestor;
    public TabletMano mano;

    /// <summary>Índice de la planta que se está mostrando.</summary>
    public int Seleccion { get; private set; }
    public Estacion EstacionActual => estaciones != null && estaciones.Length > 0 ? estaciones[Seleccion] : null;
    SoilMonitor monitor => EstacionActual != null ? EstacionActual.monitor : null;
    SimuladorLocal simulador => EstacionActual != null ? EstacionActual.simulador : null;
    PlantaBase planta => EstacionActual != null ? EstacionActual.planta : null;

    // Historial de las últimas lecturas de cada planta y cada variable (para las gráficas)
    const int PuntosHistorial = 60;
    List<float>[][] historial;
    readonly List<Action<SoilData, OrigenDatos>> suscripciones = new List<Action<SoilData, OrigenDatos>>();

    // Pestañas
    Image[] fondoPestana, puntoPestana;
    Text[] textoPestana;
    [Tooltip("Punto donde va la pantalla (centro de la pantalla de la tablet)")]
    public Transform pantalla;
    [Tooltip("Ancho de la pantalla en metros")]
    public float anchoMetros = 0.68f;

    /// <summary>Canvas de la pantalla (para las pruebas).</summary>
    public Canvas Lienzo { get; private set; }

    // ---------- Definición de las 7 variables ----------
    class Variable
    {
        public string nombre, unidad, formato;
        public float min, max;                       // rango que muestra el medidor
        public float limiteMin, idealMin, idealMax, limiteMax;
        public Func<SoilData, float> valor;
        public Func<float, NivelValor> clasificar;

        // Interfaz
        public Text textoValor, textoEstado;
        public Image chipEstado, acento, marcador;
        public RectTransform zonaMedidor;
        public LineaGrafica grafica;
    }

    readonly List<Variable> variables = new List<Variable>
    {
        new Variable { nombre = "Humedad", unidad = "%", formato = "0.0", min = 0, max = 60,
            limiteMin = SoilColor.HumLimiteBajo, idealMin = SoilColor.HumIdealMin, idealMax = SoilColor.HumIdealMax, limiteMax = SoilColor.HumLimiteAlto,
            valor = d => d.humedad, clasificar = SoilColor.Humedad },
        new Variable { nombre = "Nitrógeno (N)", unidad = "mg/kg", formato = "0.0", min = 0, max = 120,
            limiteMin = SoilColor.NLimiteBajo, idealMin = SoilColor.NIdealMin, idealMax = SoilColor.NIdealMax, limiteMax = SoilColor.NLimiteAlto,
            valor = d => d.n, clasificar = SoilColor.N },
        new Variable { nombre = "Fósforo (P)", unidad = "mg/kg", formato = "0.0", min = 0, max = 80,
            limiteMin = SoilColor.PLimiteBajo, idealMin = SoilColor.PIdealMin, idealMax = SoilColor.PIdealMax, limiteMax = SoilColor.PLimiteAlto,
            valor = d => d.p, clasificar = SoilColor.P },
        new Variable { nombre = "Potasio (K)", unidad = "mg/kg", formato = "0", min = 0, max = 400,
            limiteMin = SoilColor.KLimiteBajo, idealMin = SoilColor.KIdealMin, idealMax = SoilColor.KIdealMax, limiteMax = SoilColor.KLimiteAlto,
            valor = d => d.k, clasificar = SoilColor.K },
        new Variable { nombre = "pH", unidad = "", formato = "0.00", min = 4, max = 9,
            limiteMin = SoilColor.PhLimiteBajo, idealMin = SoilColor.PhIdealMin, idealMax = SoilColor.PhIdealMax, limiteMax = SoilColor.PhLimiteAlto,
            valor = d => d.ph, clasificar = SoilColor.Ph },
        new Variable { nombre = "Temperatura", unidad = "°C", formato = "0.0", min = 0, max = 45,
            limiteMin = SoilColor.TempLimiteBajo, idealMin = SoilColor.TempIdealMin, idealMax = SoilColor.TempIdealMax, limiteMax = SoilColor.TempLimiteAlto,
            valor = d => d.temp, clasificar = SoilColor.Temp },
        new Variable { nombre = "Conductividad (EC)", unidad = "µS/cm", formato = "0", min = 0, max = 3000,
            limiteMin = SoilColor.EcLimiteBajo, idealMin = SoilColor.EcIdealMin, idealMax = SoilColor.EcIdealMax, limiteMax = SoilColor.EcLimite,
            valor = d => d.ec, clasificar = SoilColor.Ec },
    };

    // ---------- Colores del tema ----------
    static readonly Color Fondo = new Color32(0x12, 0x16, 0x1D, 0xFF);
    static readonly Color Tarjeta = new Color32(0x1E, 0x24, 0x2E, 0xFF);
    static readonly Color TextoPrincipal = new Color32(0xF2, 0xF4, 0xF7, 0xFF);
    static readonly Color TextoSecundario = new Color32(0x9A, 0xA4, 0xB2, 0xFF);
    static readonly Color Verde = new Color32(0x4C, 0xD9, 0x64, 0xFF);
    static readonly Color Amarillo = new Color32(0xFF, 0xD1, 0x33, 0xFF);
    static readonly Color Rojo = new Color32(0xFF, 0x5A, 0x4F, 0xFF);
    static readonly Color Azul = new Color32(0x4A, 0x9E, 0xFF, 0xFF);

    const float AnchoRef = 1920f, AltoRef = 1200f;
    const float Margen = 24f, Hueco = 16f, AltoBanner = 130f, AltoBotones = 140f;

    Font fuente;
    Image banner;
    Text textoBanner, textoBannerTitulo, textoConexion, textoTiempo, textoAlertas;
    Image puntoConexion;
    Text textoMano;
    Color colorBanner = SoilColor.Sano;
    readonly PlantModel plantaPropia = new PlantModel();  // solo si no hay planta en la escena
    PlantModel ModeloPlanta => planta != null ? planta.Modelo : plantaPropia;

    void Awake()
    {
        fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        ConstruirInterfaz();
    }

    void OnEnable()
    {
        if (estaciones == null) return;
        historial = new List<float>[estaciones.Length][];
        suscripciones.Clear();
        for (int e = 0; e < estaciones.Length; e++)
        {
            historial[e] = new List<float>[variables.Count];
            for (int v = 0; v < variables.Count; v++) historial[e][v] = new List<float>();
            int indice = e;
            Action<SoilData, OrigenDatos> accion = (d, o) => AlRecibirLectura(indice, d);
            suscripciones.Add(accion);
            if (estaciones[e].monitor != null) estaciones[e].monitor.NuevaLectura += accion;
        }
    }

    void OnDisable()
    {
        if (estaciones == null) return;
        for (int e = 0; e < estaciones.Length && e < suscripciones.Count; e++)
            if (estaciones[e].monitor != null) estaciones[e].monitor.NuevaLectura -= suscripciones[e];
    }

    /// <summary>Muestra en la pantalla los datos (y el historial) de otra planta.</summary>
    public void MostrarEstacion(int i)
    {
        if (estaciones == null || i < 0 || i >= estaciones.Length) return;
        Seleccion = i;
        var d = monitor != null ? monitor.Actual : null;
        if (d != null) ActualizarTarjetas(d);
        else
        {
            foreach (var v in variables) { v.textoValor.text = "--"; v.grafica.SetValores(null); }
            textoAlertas.text = "Sin datos todavía.";
        }
    }

    // ======================= Construcción de la interfaz =======================

    void ConstruirInterfaz()
    {
        // Canvas en el mundo, del tamaño de la pantalla de la tablet (1920x1200 unidades de diseño)
        var goCanvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var raiz = (RectTransform)goCanvas.transform;
        raiz.SetParent(pantalla != null ? pantalla : transform, false);
        var canvas = goCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;   // para poder pulsar los botones con el ratón
        goCanvas.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;  // texto más nítido
        raiz.sizeDelta = new Vector2(AnchoRef, AltoRef);
        raiz.localPosition = Vector3.zero;
        raiz.localRotation = Quaternion.identity;
        raiz.localScale = Vector3.one * (anchoMetros / AnchoRef);
        Lienzo = canvas;

        // Fondo
        // Fondo: recibe los clics para que la cámara no se mueva al tocar la pantalla
        Panel("Fondo", raiz, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Fondo).raycastTarget = true;

        // ---- Franja superior: estado del suelo + conexión ----
        banner = Panel("Banner", raiz, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(Margen, -Margen - AltoBanner), new Vector2(-Margen, -Margen), SoilColor.Sano);
        var rb = banner.rectTransform;
        // Línea superior: título + resumen; debajo, el estado en grande
        textoBannerTitulo = Etiqueta("Titulo", rb, "PLANTA 1 · ESTADO DEL SUELO", 22, FontStyle.Bold, TextAnchor.UpperLeft,
            new Vector2(0, 1), new Vector2(0.25f, 1), new Vector2(32, -50), new Vector2(0, -18), Color.white);
        textoBanner = Etiqueta("Estado", rb, "Esperando datos...", 46, FontStyle.Bold, TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(0.25f, 1), new Vector2(32, 6), new Vector2(0, -48), Color.white);
        textoBanner.horizontalOverflow = HorizontalWrapMode.Wrap;
        textoBanner.verticalOverflow = VerticalWrapMode.Truncate;
        textoBanner.resizeTextForBestFit = true;
        textoBanner.resizeTextMinSize = 24;
        textoBanner.resizeTextMaxSize = 46;

        // Pestañas para elegir la planta
        int n = estaciones != null ? estaciones.Length : 0;
        fondoPestana = new Image[n]; puntoPestana = new Image[n]; textoPestana = new Text[n];
        for (int i = 0; i < n; i++)
        {
            float x0 = -1394 + i * (190 + 12), x1 = x0 + 190;   // termina antes del botón Tomar
            var img = Panel("Tab " + estaciones[i].nombre, rb, new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(x0, -44), new Vector2(x1, 44), new Color(0, 0, 0, 0.45f));
            img.raycastTarget = true;
            var boton = img.gameObject.AddComponent<Button>();
            boton.targetGraphic = img;
            int indice = i;
            boton.onClick.AddListener(() => ElegirPlanta(indice));
            puntoPestana[i] = Panel("Punto", img.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(20, -12), new Vector2(44, 12), TextoSecundario);
            textoPestana[i] = Etiqueta("Texto", img.rectTransform, estaciones[i].nombre, 30, FontStyle.Bold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(44, 0), Vector2.zero, Color.white);
            fondoPestana[i] = img;
        }

        // Indicador de conexión (cápsula oscura a la derecha del banner)
        var capsula = Panel("Conexion", rb, new Vector2(1, 0.5f), new Vector2(1, 0.5f),
            new Vector2(-560, -46), new Vector2(-24, 46), new Color(0, 0, 0, 0.45f));
        puntoConexion = Panel("Punto", capsula.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
            new Vector2(24, -12), new Vector2(48, 12), TextoSecundario);
        textoConexion = Etiqueta("TextoConexion", capsula.rectTransform, "Buscando datos...", 28, FontStyle.Bold, TextAnchor.UpperLeft,
            Vector2.zero, Vector2.one, new Vector2(64, 0), new Vector2(-16, -10), Color.white);
        textoTiempo = Etiqueta("Tiempo", capsula.rectTransform, "", 20, FontStyle.Normal, TextAnchor.LowerLeft,
            Vector2.zero, Vector2.one, new Vector2(64, 10), new Vector2(-16, 0), new Color(1, 1, 1, 0.8f));

        // Botón para tomar / soltar la tablet
        var imgMano = Panel("Boton Mano", rb, new Vector2(1, 0.5f), new Vector2(1, 0.5f),
            new Vector2(-780, -40), new Vector2(-580, 40), new Color(0, 0, 0, 0.45f));
        imgMano.raycastTarget = true;
        var botonMano = imgMano.gameObject.AddComponent<Button>();
        botonMano.targetGraphic = imgMano;
        botonMano.onClick.AddListener(() => { if (mano != null) mano.Alternar(); });
        textoMano = Etiqueta("Texto", imgMano.rectTransform, "Tomar", 30, FontStyle.Bold, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.white);

        // ---- Rejilla de tarjetas (4 x 2): 7 variables + alertas ----
        float arriba = Margen + AltoBanner + Hueco;
        float abajo = Margen + AltoBotones + Hueco;
        float anchoCelda = (AnchoRef - 2 * Margen - 3 * Hueco) / 4f;
        float altoCelda = (AltoRef - arriba - abajo - Hueco) / 2f;

        for (int i = 0; i < 8; i++)
        {
            int col = i % 4, fila = i / 4;
            float x = Margen + col * (anchoCelda + Hueco);
            float y = arriba + fila * (altoCelda + Hueco);
            // Anclado arriba-izquierda, en unidades de referencia
            var celda = Panel(i < 7 ? "Tarjeta " + variables[i].nombre : "Alertas", raiz,
                new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(x, -y - altoCelda), new Vector2(x + anchoCelda, -y), Tarjeta);
            // Escala horizontal: el lienzo de referencia puede ser más ancho o estrecho que 1920
            EstirarHorizontal(celda.rectTransform, x, anchoCelda);

            if (i < 7) ConstruirTarjeta(variables[i], celda.rectTransform);
            else ConstruirAlertas(celda.rectTransform);
        }

        // ---- Botones de eventos ----
        var barra = Crear("Botones", raiz, new Vector2(0, 0), new Vector2(1, 0),
            new Vector2(Margen, Margen), new Vector2(-Margen, Margen + AltoBotones));
        string[] nombres = { "Regar", "Fertilizar", "Sobrefertilizar", "Sequía" };
        EventoSuelo[] eventos = { EventoSuelo.Regar, EventoSuelo.Fertilizar, EventoSuelo.Sobrefertilizar, EventoSuelo.Sequia };
        Color[] colores = { new Color32(0x2D, 0x7F, 0xF9, 0xFF), new Color32(0x2E, 0xA0, 0x4F, 0xFF),
                            new Color32(0xD6, 0x45, 0x3D, 0xFF), new Color32(0xC9, 0x8A, 0x1E, 0xFF) };
        for (int i = 0; i < 4; i++)
        {
            float a0 = i / 4f, a1 = (i + 1) / 4f;
            var img = Panel("Boton " + nombres[i], barra, new Vector2(a0, 0), new Vector2(a1, 1),
                new Vector2(i == 0 ? 0 : Hueco / 2, 0), new Vector2(i == 3 ? 0 : -Hueco / 2, 0), colores[i]);
            img.raycastTarget = true; // necesario para recibir toques
            var boton = img.gameObject.AddComponent<Button>();
            boton.targetGraphic = img;
            var ev = eventos[i];
            boton.onClick.AddListener(() => Enviar(ev));
            Etiqueta("Texto", img.rectTransform, nombres[i], 40, FontStyle.Bold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.white);
        }
    }

    // Convierte la posición x/ancho de referencia en anclas relativas (se adapta a 16:9, 16:10, 4:3...)
    static void EstirarHorizontal(RectTransform rt, float x, float ancho)
    {
        float y0 = rt.offsetMin.y, y1 = rt.offsetMax.y;
        rt.anchorMin = new Vector2(x / AnchoRef, 1);
        rt.anchorMax = new Vector2((x + ancho) / AnchoRef, 1);
        rt.offsetMin = new Vector2(0, y0);
        rt.offsetMax = new Vector2(0, y1);
    }

    void ConstruirTarjeta(Variable v, RectTransform t)
    {
        // Barra de color a la izquierda que indica el estado
        v.acento = Panel("Acento", t, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(8, 0), TextoSecundario);

        Etiqueta("Nombre", t, v.nombre, 28, FontStyle.Bold, TextAnchor.UpperLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -60), new Vector2(-150, -18), TextoSecundario);

        v.chipEstado = Panel("Chip", t, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-140, -58), new Vector2(-20, -20), TextoSecundario);
        v.textoEstado = Etiqueta("Estado", v.chipEstado.rectTransform, "—", 22, FontStyle.Bold, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Fondo);

        v.textoValor = Etiqueta("Valor", t, "--", 76, FontStyle.Bold, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -160), new Vector2(-20, -66), TextoPrincipal);
        v.textoValor.supportRichText = true;

        // Medidor: bandas bajo / ideal / alto y un marcador
        v.zonaMedidor = Crear("Medidor", t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -200), new Vector2(-28, -176));
        Banda(v, v.min, v.limiteMin, Rojo);
        Banda(v, v.limiteMin, v.idealMin, Amarillo);
        Banda(v, v.idealMin, v.idealMax, Verde);
        Banda(v, v.idealMax, v.limiteMax, Amarillo);
        Banda(v, v.limiteMax, v.max, Rojo);
        v.marcador = Panel("Marcador", v.zonaMedidor, new Vector2(0, 0), new Vector2(0, 1), new Vector2(-4, -10), new Vector2(4, 10), Color.white);
        var contorno = v.marcador.gameObject.AddComponent<Outline>();
        contorno.effectColor = Fondo;
        contorno.effectDistance = new Vector2(2, 2);

        Etiqueta("Min", t, v.min.ToString("0.#"), 18, FontStyle.Normal, TextAnchor.UpperLeft,
            new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(28, -232), new Vector2(0, -206), TextoSecundario);
        Etiqueta("Ideal", t, $"ideal {v.idealMin:0.#}–{v.idealMax:0.#}", 18, FontStyle.Normal, TextAnchor.UpperCenter,
            new Vector2(0.25f, 1), new Vector2(0.75f, 1), new Vector2(0, -232), new Vector2(0, -206), TextoSecundario);
        Etiqueta("Max", t, v.max.ToString("0.#"), 18, FontStyle.Normal, TextAnchor.UpperRight,
            new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -232), new Vector2(-28, -206), TextoSecundario);

        // Gráfica de las últimas lecturas
        var goGraf = new GameObject("Grafica", typeof(RectTransform), typeof(CanvasRenderer), typeof(LineaGrafica));
        var rg = (RectTransform)goGraf.transform;
        rg.SetParent(t, false);
        rg.anchorMin = new Vector2(0, 0); rg.anchorMax = new Vector2(1, 1);
        rg.offsetMin = new Vector2(28, 20); rg.offsetMax = new Vector2(-20, -246);
        v.grafica = goGraf.GetComponent<LineaGrafica>();
        v.grafica.minimo = v.min; v.grafica.maximo = v.max;
        v.grafica.idealMin = v.idealMin; v.grafica.idealMax = v.idealMax;
        v.grafica.colorLinea = Azul;
        v.grafica.raycastTarget = false;
    }

    void Banda(Variable v, float desde, float hasta, Color c)
    {
        if (hasta <= desde) return;
        float a0 = Mathf.InverseLerp(v.min, v.max, desde), a1 = Mathf.InverseLerp(v.min, v.max, hasta);
        var img = Panel("Banda", v.zonaMedidor, new Vector2(a0, 0), new Vector2(a1, 1), Vector2.zero, Vector2.zero, c);
        var col = img.color; col.a = 0.55f; img.color = col;
    }

    void ConstruirAlertas(RectTransform t)
    {
        Etiqueta("Titulo", t, "Alertas", 30, FontStyle.Bold, TextAnchor.UpperLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -64), new Vector2(-20, -18), TextoPrincipal);
        textoAlertas = Etiqueta("Lista", t, "Sin datos todavía.", 24, FontStyle.Normal, TextAnchor.UpperLeft,
            Vector2.zero, Vector2.one, new Vector2(28, 20), new Vector2(-20, -76), TextoPrincipal);
        textoAlertas.supportRichText = true;
        textoAlertas.lineSpacing = 1.15f;
        textoAlertas.horizontalOverflow = HorizontalWrapMode.Wrap;
        textoAlertas.verticalOverflow = VerticalWrapMode.Truncate;
    }

    // ======================= Actualización =======================

    void ElegirPlanta(int i)
    {
        if (gestor != null) gestor.Seleccionar(i);   // camina hasta ella y resalta la maceta
        else MostrarEstacion(i);
    }

    void AlRecibirLectura(int estacion, SoilData d)
    {
        // Guarda el historial de todas las plantas, aunque no se estén mostrando
        for (int i = 0; i < variables.Count; i++)
        {
            var h = historial[estacion][i];
            h.Add(variables[i].valor(d));
            if (h.Count > PuntosHistorial) h.RemoveAt(0);
        }
        if (estacion == Seleccion) ActualizarTarjetas(d);
    }

    void ActualizarTarjetas(SoilData d)
    {
        for (int i = 0; i < variables.Count; i++)
        {
            var v = variables[i];
            float valor = v.valor(d);
            var nivel = v.clasificar(valor);
            Color c = ColorNivel(nivel);

            string unidad = string.IsNullOrEmpty(v.unidad) ? "" : $" <size=32><color=#9AA4B2>{v.unidad}</color></size>";
            v.textoValor.text = valor.ToString(v.formato) + unidad;
            v.textoValor.color = TextoPrincipal;
            v.textoEstado.text = nivel == NivelValor.Ideal ? "Ideal" : nivel == NivelValor.Aviso ? "Aviso" : "Crítico";
            v.chipEstado.color = c;
            v.acento.color = c;

            float x = Mathf.Clamp01(Mathf.InverseLerp(v.min, v.max, valor));
            v.marcador.rectTransform.anchorMin = new Vector2(x, 0);
            v.marcador.rectTransform.anchorMax = new Vector2(x, 1);

            v.grafica.colorLinea = nivel == NivelValor.Ideal ? Azul : c;
            v.grafica.SetValores(historial != null ? historial[Seleccion][i] : null);
        }
        ActualizarAlertas(d);
    }

    void ActualizarAlertas(SoilData d)
    {
        var sb = new StringBuilder();
        var estado = SoilColor.Evaluar(d);
        int n = 0;
        foreach (var v in variables)
        {
            float valor = v.valor(d);
            var nivel = v.clasificar(valor);
            if (nivel == NivelValor.Ideal) continue;
            string hex = ColorUtility.ToHtmlStringRGB(ColorNivel(nivel));
            string sentido = valor < v.idealMin ? "bajo" : "alto";
            if (v.nombre == "Humedad") sentido = valor < v.idealMin ? "baja" : "alta";
            if (v.nombre == "Temperatura" || v.nombre == "Conductividad (EC)") sentido = valor < v.idealMin ? "baja" : "alta";
            sb.Append($"<color=#{hex}>●</color> {v.nombre} {sentido}: {valor.ToString(v.formato)} {v.unidad}\n");
            n++;
        }
        if (n == 0) sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(Verde)}>●</color> Todo dentro del rango ideal.\n");
        string estadoPlanta = ModeloPlanta.Estado(d);
        Color colPlanta = estadoPlanta == "Planta sana" ? Verde
            : (ModeloPlanta.Podredumbre > 0.6f || ModeloPlanta.Marchitez > 0.7f) ? Rojo : Amarillo;
        sb.Append($"\n<color=#{ColorUtility.ToHtmlStringRGB(colPlanta)}><b>Planta: {estadoPlanta}</b></color>");
        sb.Append($"\n<color=#9AA4B2>Diagnóstico: {estado.motivo}</color>");
        textoAlertas.text = sb.ToString();
    }

    void Update()
    {
        var d = monitor != null ? monitor.Actual : null;
        if (planta == null) plantaPropia.Avanzar(Time.deltaTime * 1f, d); // 1 s real = 1 h simulada

        // Franja de estado: color y texto de SoilColor, con transición suave (~1 s)
        var estado = SoilColor.Evaluar(d);
        float k = 1f - Mathf.Exp(-3f * Time.deltaTime);
        colorBanner = Color.Lerp(colorBanner, estado.color, k);
        banner.color = colorBanner;
        textoBanner.text = d == null ? "Esperando datos..." : estado.motivo;
        Color texto = Luminancia(colorBanner) > 0.5f ? new Color(0.08f, 0.08f, 0.08f) : Color.white;
        textoBanner.color = texto;
        textoBannerTitulo.color = new Color(texto.r, texto.g, texto.b, 0.9f);
        if (EstacionActual != null) textoBannerTitulo.text = EstacionActual.nombre.ToUpper() + " · ESTADO DEL SUELO";

        // Pestañas: la elegida resaltada; el punto indica el estado de cada planta
        for (int i = 0; fondoPestana != null && i < fondoPestana.Length; i++)
        {
            bool elegida = i == Seleccion;
            fondoPestana[i].color = elegida ? new Color(1f, 1f, 1f, 0.9f) : new Color(0f, 0f, 0f, 0.45f);
            textoPestana[i].color = elegida ? Fondo : Color.white;
            puntoPestana[i].color = ColorNivel(estaciones[i].NivelGeneral());
        }

        // Indicador de conexión
        if (textoMano != null) textoMano.text = mano != null && mano.EnLaMano ? "Soltar" : "Tomar";

        var origen = monitor != null ? monitor.Origen : OrigenDatos.SinDatos;
        switch (origen)
        {
            case OrigenDatos.Esp32: Conexion("ESP32 conectado", Verde); break;
            case OrigenDatos.SimuladorLocal: Conexion("Modo simulado local", Amarillo); break;
            default: Conexion("Buscando datos...", TextoSecundario); break;
        }
        textoTiempo.text = d == null ? "Esperando datos del ESP32 (UDP 5005)"
            : $"Tiempo simulado: {d.t:0.0} h (día {Mathf.FloorToInt(d.t / 24f) + 1})";
    }

    void Conexion(string texto, Color c)
    {
        textoConexion.text = texto;
        // El punto parpadea suavemente cuando hay conexión real
        float a = c == Verde ? 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 2f)) : 1f;
        puntoConexion.color = new Color(c.r, c.g, c.b, a);
    }

    void Enviar(EventoSuelo ev)
    {
        // Actúa sobre la planta elegida: en modo simulado se aplica aquí; si no, se envía a su ESP32
        if (simulador != null && simulador.Activo) simulador.Aplicar(ev);
        else if (receptor != null) receptor.EnviarEvento(ev, monitor);
    }

    // ======================= Utilidades =======================

    static Color ColorNivel(NivelValor n) => n == NivelValor.Ideal ? Verde : n == NivelValor.Aviso ? Amarillo : Rojo;

    static float Luminancia(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

    static RectTransform Crear(string nombre, Transform padre, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = new GameObject(nombre, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(padre, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = oMin; rt.offsetMax = oMax;
        return rt;
    }

    static Image Panel(string nombre, Transform padre, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color color)
    {
        var rt = Crear(nombre, padre, aMin, aMax, oMin, oMax);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    Text Etiqueta(string nombre, Transform padre, string texto, int tam, FontStyle estilo, TextAnchor alineacion,
                  Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color color)
    {
        var rt = Crear(nombre, padre, aMin, aMax, oMin, oMax);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = fuente;
        t.text = texto;
        t.fontSize = tam;
        t.fontStyle = estilo;
        t.alignment = alineacion;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
