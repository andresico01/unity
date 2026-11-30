using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Cámara fija que solo se mueve con el ratón o el teclado:
///   - arrastrar con el botón izquierdo: girar alrededor de la escena
///   - rueda: acercar / alejar (con límites)
///   - arrastrar con el botón derecho o central: desplazar la vista
///   - tecla T: acercarse a la tablet (si está en su soporte)
///   - tecla R o doble clic en el fondo: vista general de las tres plantas
///   - al elegir una planta (pestañas de la tablet o teclas 1-3) la cámara "camina" hasta ella
/// No reacciona cuando el puntero está sobre la tablet (para pulsar sus botones o moverla).
/// Los cambios de vista son suaves y, al terminar, la cámara queda quieta.
/// </summary>
public class CamaraRaton : MonoBehaviour
{
    [Header("Vista general (tecla R)")]
    public Vector3 objetivoInicial = new Vector3(0f, 0.3f, 0f);
    public float yawInicial = 0f;
    public float pitchInicial = 30f;
    public float distanciaInicial = 7.5f;

    [Header("Delante de una planta")]
    [Tooltip("Punto que mira la cámara respecto al centro de la maceta")]
    public Vector3 desplazamientoPlanta = new Vector3(0.25f, 0.1f, -0.1f);
    public float yawPlanta = 15f, pitchPlanta = 20f, distanciaPlanta = 2.4f;
    [Tooltip("Velocidad al caminar (m/s)")]
    public float velocidadPaso = 1.4f;
    [Tooltip("Altura del vaivén de la cabeza al caminar (m)")]
    public float vaivenPaso = 0.03f;

    [Header("Tablet")]
    [Tooltip("Centro de la pantalla de la tablet (la cámara se coloca delante con T)")]
    public Transform pantallaTablet;
    [Tooltip("Distancia a la pantalla al enfocar la tablet")]
    public float distanciaTablet = 0.7f;
    [Tooltip("Tablet que se puede tomar con la mano (la cámara ignora el ratón sobre ella)")]
    public TabletMano tabletMano;

    public float sensibilidadGiro = 0.25f;     // grados por píxel
    public float sensibilidadZoom = 0.15f;
    public float distanciaMin = 0.5f, distanciaMax = 6f;
    public float pitchMin = 5f, pitchMax = 85f;
    [Tooltip("Rapidez de las transiciones de vista")]
    public float suavizado = 8f;

    public bool EnfocandoTablet { get; private set; }
    public bool Caminando { get; private set; }

    // Paseo: desde / hasta
    Vector3 objetivoDesde, objetivoHasta;
    float yawDesde, yawHasta, pitchDesde, pitchHasta, distDesde, distHasta;
    float progresoPaseo, duracionPaseo;

    Vector3 objetivo;
    float yaw, pitch, distancia;
    Vector3 ultimoRaton;
    bool arrastrando;
    float ultimoClic = -1f;
    Vector3 posDeseada;
    Quaternion rotDeseada;

    void Awake()
    {
        objetivo = objetivoInicial; yaw = yawInicial; pitch = pitchInicial; distancia = distanciaInicial;
        CalcularVistaOrbita();
        transform.SetPositionAndRotation(posDeseada, rotDeseada);   // sin transición al empezar
    }

    /// <summary>
    /// Camina hasta quedar delante de una maceta. Si instantaneo es true, aparece allí sin animación.
    /// </summary>
    public void CaminarHacia(Vector3 centroMaceta, bool instantaneo = false)
    {
        EnfocandoTablet = false;
        objetivoDesde = objetivo; yawDesde = yaw; pitchDesde = pitch; distDesde = distancia;
        objetivoHasta = centroMaceta + desplazamientoPlanta;
        yawHasta = yawPlanta; pitchHasta = pitchPlanta; distHasta = distanciaPlanta;
        if (instantaneo)
        {
            objetivo = objetivoHasta; yaw = yawHasta; pitch = pitchHasta; distancia = distHasta;
            CalcularVistaOrbita();
            transform.SetPositionAndRotation(posDeseada, rotDeseada);
            Caminando = false;
            return;
        }
        // La duración depende de la distancia a recorrer (entre 1,5 y 2,5 s)
        float recorrido = Vector3.Distance(transform.position, objetivoHasta + Quaternion.Euler(pitchHasta, yawHasta, 0f) * new Vector3(0, 0, -distHasta));
        duracionPaseo = Mathf.Clamp(recorrido / velocidadPaso, 1.5f, 2.5f);
        progresoPaseo = 0f;
        Caminando = true;
    }

    /// <summary>Vuelve (con suavidad) a la vista general de las tres plantas.</summary>
    public void Reiniciar()
    {
        EnfocandoTablet = false;
        Caminando = false;
        objetivo = objetivoInicial; yaw = yawInicial; pitch = pitchInicial; distancia = distanciaInicial;
        CalcularVistaOrbita();
    }

    /// <summary>Se coloca (con suavidad) justo delante de la pantalla de la tablet.</summary>
    public void EnfocarTablet()
    {
        if (pantallaTablet == null) return;
        if (tabletMano != null && tabletMano.EnLaMano) return;   // ya la tienes en la mano
        EnfocandoTablet = true;
        // La pantalla se ve desde su lado -Z (el lado hacia el que "mira" el Canvas)
        posDeseada = pantallaTablet.position - pantallaTablet.forward * distanciaTablet;
        rotDeseada = Quaternion.LookRotation(pantallaTablet.forward, pantallaTablet.up);
    }

    void Update()
    {
        if (Caminando) { AvanzarPaseo(); return; }

        Vector3 raton = Input.mousePosition;
        bool sobreUI = (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                       || (tabletMano != null && (tabletMano.Arrastrando || tabletMano.PunteroSobreTablet(raton)));

        if (Input.GetKeyDown(KeyCode.R)) Reiniciar();
        if (Input.GetKeyDown(KeyCode.T)) EnfocarTablet();

        bool pulsado = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
        if (pulsado && !sobreUI)
        {
            arrastrando = true;
            ultimoRaton = raton;
            if (Input.GetMouseButtonDown(0))
            {
                if (Time.unscaledTime - ultimoClic < 0.3f) DobleClic(raton);
                ultimoClic = Time.unscaledTime;
            }
        }
        if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2)) arrastrando = false;

        if (arrastrando)
        {
            Vector3 delta = raton - ultimoRaton;
            ultimoRaton = raton;
            if (delta.sqrMagnitude > 0f)
            {
                if (EnfocandoTablet) SalirDeEnfoque();
                if (Input.GetMouseButton(0))
                {
                    yaw += delta.x * sensibilidadGiro;
                    pitch = Mathf.Clamp(pitch - delta.y * sensibilidadGiro, pitchMin, pitchMax);
                }
                else
                {
                    float f = distancia * 0.0015f;   // desplazamiento proporcional a la distancia
                    objetivo -= transform.right * delta.x * f + transform.up * delta.y * f;
                }
                CalcularVistaOrbita();
            }
        }

        float rueda = Input.mouseScrollDelta.y;
        bool mayus = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);   // Mayús + rueda = mover la tablet
        if (Mathf.Abs(rueda) > 0.01f && !sobreUI && !(mayus && tabletMano != null && tabletMano.EnLaMano))
        {
            if (EnfocandoTablet) SalirDeEnfoque();
            distancia = Mathf.Clamp(distancia * (1f - rueda * sensibilidadZoom), distanciaMin, distanciaMax);
            CalcularVistaOrbita();
        }

        // Movimiento suave hacia la vista deseada (se detiene al llegar)
        float k = 1f - Mathf.Exp(-suavizado * Time.unscaledDeltaTime);
        if ((transform.position - posDeseada).sqrMagnitude > 1e-8f || Quaternion.Angle(transform.rotation, rotDeseada) > 0.01f)
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, posDeseada, k),
                                             Quaternion.Slerp(transform.rotation, rotDeseada, k));
    }

    void AvanzarPaseo()
    {
        progresoPaseo = Mathf.Min(1f, progresoPaseo + Time.deltaTime / duracionPaseo);
        float s = Mathf.SmoothStep(0f, 1f, progresoPaseo);   // arranca y frena suave
        objetivo = Vector3.Lerp(objetivoDesde, objetivoHasta, s);
        yaw = Mathf.LerpAngle(yawDesde, yawHasta, s);
        pitch = Mathf.Lerp(pitchDesde, pitchHasta, s);
        distancia = Mathf.Lerp(distDesde, distHasta, s);
        CalcularVistaOrbita();

        // Vaivén de la cabeza: pasos (~1,8 por segundo) que se notan más en mitad del camino
        float intensidad = Mathf.Sin(Mathf.PI * progresoPaseo);
        float fasePaso = progresoPaseo * duracionPaseo * 1.8f * 2f * Mathf.PI;
        Vector3 bote = Vector3.up * (Mathf.Abs(Mathf.Sin(fasePaso)) * vaivenPaso * intensidad);
        Quaternion balanceo = Quaternion.Euler(0f, 0f, Mathf.Sin(fasePaso) * 0.8f * intensidad);
        transform.SetPositionAndRotation(posDeseada + bote, rotDeseada * balanceo);

        if (progresoPaseo >= 1f) Caminando = false;
    }

    void DobleClic(Vector3 raton)
    {
        Reiniciar();   // doble clic en el fondo: vista general (sobre la tablet lo gestiona TabletMano)
    }

    // Al mover la cámara estando delante de la tablet, se pasa a girar alrededor de ella
    void SalirDeEnfoque()
    {
        EnfocandoTablet = false;
        objetivo = pantallaTablet != null ? pantallaTablet.position : objetivo;
        Vector3 desde = transform.position - objetivo;
        distancia = Mathf.Clamp(desde.magnitude, distanciaMin, distanciaMax);
        var e = Quaternion.LookRotation(-desde.normalized).eulerAngles;
        yaw = e.y;
        pitch = Mathf.Clamp(e.x > 180f ? e.x - 360f : e.x, pitchMin, pitchMax);
    }

    void CalcularVistaOrbita()
    {
        rotDeseada = Quaternion.Euler(pitch, yaw, 0f);
        posDeseada = objetivo + rotDeseada * new Vector3(0f, 0f, -distancia);
    }
}
