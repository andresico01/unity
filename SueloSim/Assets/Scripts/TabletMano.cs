using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Permite "tomar" la tablet con la mano:
///   - H, el botón "Tomar" de la pantalla o doble clic en el marco: la tablet vuela desde su
///     soporte hasta delante de la cámara, un poco abajo a la derecha, inclinada hacia ti.
///     Sigue a la cámara con un pequeño retraso y un leve balanceo, como si la sostuvieras.
///   - Con la tablet en la mano:
///       · arrastrar con el botón izquierdo sobre el marco o una zona vacía de la pantalla: moverla
///       · rueda sobre la tablet (o Mayús + rueda en cualquier sitio): acercarla / alejarla
///       · arrastrar con el botón derecho sobre la tablet, o Q / E: girarla
///   - H otra vez (o "Soltar"): vuelve a su soporte en la mesa.
/// Los botones de la pantalla siguen funcionando y no inician el arrastre.
/// </summary>
public class TabletMano : MonoBehaviour
{
    [Tooltip("Parte de la tablet que se mueve (cuerpo con la pantalla)")]
    public Transform cuerpo;
    [Tooltip("Colisionador del marco de la tablet")]
    public Collider marco;
    public Camera camara;

    [Header("Posición en la mano (relativa a la cámara)")]
    public Vector3 posicionMano = new Vector3(0.22f, -0.07f, 1.2f);
    public Vector3 inclinacionMano = new Vector3(10f, -8f, 2f);   // grados (x = hacia ti, y = giro, z = ladeo)
    [Tooltip("Rapidez con que la tablet sigue a la mano")]
    public float seguimiento = 10f;
    [Tooltip("Duración aproximada del vuelo entre el soporte y la mano (s)")]
    public float duracionVuelo = 0.4f;
    [Tooltip("Intensidad del balanceo de la mano (0 = quieta)")]
    public float balanceo = 1f;
    public float distanciaMin = 0.45f, distanciaMax = 1.6f;

    public bool EnLaMano { get; private set; }

    /// <summary>true mientras el ratón está moviendo la tablet (la cámara no debe moverse).</summary>
    public bool Arrastrando { get; private set; }

    Vector3 posLocalSoporte;
    Quaternion rotLocalSoporte;
    Vector3 offset;          // posición actual en la mano (espacio de la cámara)
    Vector3 giroExtra;       // giro extra aplicado por el usuario
    float vuelo;             // 0 = en el soporte, 1 = en la mano
    int botonArrastre = -1;
    Vector3 ultimoRaton;
    float ultimoClicMarco = -1f;
    readonly List<RaycastResult> resultados = new List<RaycastResult>();

    void Start()
    {
        if (camara == null) camara = Camera.main;
        posLocalSoporte = cuerpo.localPosition;
        rotLocalSoporte = cuerpo.localRotation;
        offset = posicionMano;
    }

    /// <summary>Toma la tablet o la deja en su soporte.</summary>
    public void Alternar()
    {
        EnLaMano = !EnLaMano;
        if (EnLaMano) { offset = posicionMano; giroExtra = Vector3.zero; }
        Arrastrando = false;
        botonArrastre = -1;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.H)) Alternar();

        Vector3 raton = Input.mousePosition;
        bool sobreTablet = PunteroSobreTablet(raton);
        bool sobreBoton = PunteroSobreBoton(raton);

        // Doble clic en el marco (fuera de los botones): tomar / soltar
        if (Input.GetMouseButtonDown(0) && sobreTablet && !sobreBoton)
        {
            if (Time.unscaledTime - ultimoClicMarco < 0.3f) { Alternar(); ultimoClicMarco = -1f; return; }
            ultimoClicMarco = Time.unscaledTime;
        }

        if (!EnLaMano) return;

        // Empezar a arrastrar la tablet (izquierdo = mover, derecho = girar)
        if (sobreTablet && !sobreBoton)
        {
            if (Input.GetMouseButtonDown(0)) { botonArrastre = 0; Arrastrando = true; ultimoRaton = raton; }
            else if (Input.GetMouseButtonDown(1)) { botonArrastre = 1; Arrastrando = true; ultimoRaton = raton; }
        }
        if (Arrastrando && !Input.GetMouseButton(botonArrastre)) { Arrastrando = false; botonArrastre = -1; }

        if (Arrastrando)
        {
            Vector3 delta = raton - ultimoRaton;
            ultimoRaton = raton;
            if (botonArrastre == 0)
            {
                // Mover en el plano de la vista, proporcional a la distancia
                float metrosPorPixel = 2f * offset.z * Mathf.Tan(camara.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
                offset.x += delta.x * metrosPorPixel;
                offset.y += delta.y * metrosPorPixel;
            }
            else
            {
                giroExtra.y += delta.x * 0.3f;
                giroExtra.x = Mathf.Clamp(giroExtra.x - delta.y * 0.3f, -45f, 45f);
            }
        }

        // Acercar / alejar con la rueda
        float rueda = Input.mouseScrollDelta.y;
        bool mayus = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (Mathf.Abs(rueda) > 0.01f && (sobreTablet || mayus))
            offset.z = Mathf.Clamp(offset.z * (1f - rueda * 0.08f), distanciaMin, distanciaMax);

        // Girar con Q / E
        if (Input.GetKey(KeyCode.Q)) giroExtra.y -= 60f * Time.deltaTime;
        if (Input.GetKey(KeyCode.E)) giroExtra.y += 60f * Time.deltaTime;

        // Que no se salga de la pantalla
        float mitadAlto = offset.z * Mathf.Tan(camara.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float mitadAncho = mitadAlto * camara.aspect;
        offset.x = Mathf.Clamp(offset.x, -mitadAncho * 0.85f, mitadAncho * 0.85f);
        offset.y = Mathf.Clamp(offset.y, -mitadAlto * 0.85f, mitadAlto * 0.85f);
    }

    void LateUpdate()
    {
        // Vuelo entre el soporte y la mano (SmoothStep para que acelere y frene)
        vuelo = Mathf.MoveTowards(vuelo, EnLaMano ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, duracionVuelo));
        float s = Mathf.SmoothStep(0f, 1f, vuelo);

        Transform padre = cuerpo.parent;
        Vector3 posSoporte = padre.TransformPoint(posLocalSoporte);
        Quaternion rotSoporte = padre.rotation * rotLocalSoporte;

        // Pose en la mano, con un leve balanceo (respiración)
        float t = Time.time;
        Vector3 vaiven = balanceo * new Vector3(Mathf.Sin(t * 0.9f) * 0.004f, Mathf.Sin(t * 1.3f) * 0.005f, 0f);
        Vector3 posMano = camara.transform.TransformPoint(offset + vaiven);
        Quaternion rotMano = camara.transform.rotation
                             * Quaternion.Euler(inclinacionMano + giroExtra + balanceo * new Vector3(Mathf.Sin(t * 1.1f) * 0.6f, 0f, Mathf.Sin(t * 0.7f) * 0.8f));

        if (vuelo <= 0f)
        {
            cuerpo.localPosition = posLocalSoporte;
            cuerpo.localRotation = rotLocalSoporte;
            return;
        }

        Vector3 objetivoPos = Vector3.Lerp(posSoporte, posMano, s);
        Quaternion objetivoRot = Quaternion.Slerp(rotSoporte, rotMano, s);
        if (vuelo >= 1f)
        {
            // En la mano: la sigue con un pequeño retraso
            float k = 1f - Mathf.Exp(-seguimiento * Time.deltaTime);
            cuerpo.SetPositionAndRotation(Vector3.Lerp(cuerpo.position, objetivoPos, k), Quaternion.Slerp(cuerpo.rotation, objetivoRot, k));
        }
        else cuerpo.SetPositionAndRotation(objetivoPos, objetivoRot);
    }

    /// <summary>true si el puntero está sobre la tablet (marco o pantalla).</summary>
    public bool PunteroSobreTablet(Vector3 raton)
    {
        return marco != null && camara != null && marco.Raycast(camara.ScreenPointToRay(raton), out _, 100f);
    }

    bool PunteroSobreBoton(Vector3 raton)
    {
        if (EventSystem.current == null) return false;
        var datos = new PointerEventData(EventSystem.current) { position = raton };
        resultados.Clear();
        EventSystem.current.RaycastAll(datos, resultados);
        foreach (var r in resultados)
            if (r.gameObject.GetComponentInParent<Selectable>() != null) return true;
        return false;
    }
}
