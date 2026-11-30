using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Construye la escena "Main" con primitivas: maceta con tierra, placa ESP32,
/// sondas, cámara orbitando, luz y el sistema de scripts.
/// Se puede ejecutar desde el menú "SueloSim > Construir escena Main" o en
/// batchmode con -executeMethod ConstruirEscena.Construir
/// </summary>
public static class ConstruirEscena
{
    const string RutaEscena = "Assets/Scenes/Main.unity";
    const string CarpetaMateriales = "Assets/Materials";

    [MenuItem("SueloSim/Construir escena Main")]
    public static void Construir()
    {
        Directory.CreateDirectory(CarpetaMateriales);
        Directory.CreateDirectory("Assets/Scenes");

        var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ----- Materiales -----
        var matSuelo = CrearMaterial("Suelo", SoilColor.Sano, 0.15f, 0f);
        var matMaceta = CrearMaterial("Maceta", new Color(0.62f, 0.33f, 0.20f), 0.25f, 0f);
        var matMesa = CrearMaterial("Mesa", new Color(0.55f, 0.55f, 0.58f), 0.2f, 0f);
        var matPlaca = CrearMaterial("PlacaESP32", new Color(0.05f, 0.12f, 0.35f), 0.5f, 0f);
        var matChip = CrearMaterial("Chip", new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.3f);
        var matSonda = CrearMaterial("Sonda", new Color(0.78f, 0.78f, 0.80f), 0.8f, 1f);
        var matCable = CrearMaterial("Cable", new Color(0.1f, 0.1f, 0.1f), 0.3f, 0f);

        // ----- Luz -----
        var luz = new GameObject("Luz direccional");
        var l = luz.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 1.1f;
        l.shadows = LightShadows.Soft;
        luz.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);

        // ----- Cámara -----
        var cam = new GameObject("Main Camera");
        cam.tag = "MainCamera";
        var c = cam.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.62f, 0.75f, 0.86f);
        c.fieldOfView = 45f;
        cam.AddComponent<AudioListener>();
        // Cámara fija: solo se mueve con el ratón
        var camRaton = cam.AddComponent<CamaraRaton>();
        Quaternion rotIni = Quaternion.Euler(camRaton.pitchInicial, camRaton.yawInicial, 0f);
        cam.transform.position = camRaton.objetivoInicial + rotIni * new Vector3(0f, 0f, -camRaton.distanciaInicial);
        cam.transform.rotation = rotIni;

        // ----- Mesa larga para las tres macetas -----
        Cubo("Mesa", null, new Vector3(0f, -0.05f, 0f), new Vector3(9f, 0.1f, 3.2f), matMesa);

        var matHoja = CrearMaterial("Hoja", new Color(0.20f, 0.52f, 0.16f), 0.25f, 0f);
        var matTallo = CrearMaterial("Tallo", new Color(0.28f, 0.50f, 0.20f), 0.2f, 0f);
        var matResalte = CrearMaterial("Resalte", new Color(0.45f, 0.85f, 1f), 0.3f, 0f);
        matResalte.EnableKeyword("_EMISSION");
        matResalte.SetColor("_EmissionColor", new Color(0.3f, 0.6f, 0.8f));

        // ----- Sistema (scripts comunes) -----
        var sistema = new GameObject("Sistema");
        var receptor = sistema.AddComponent<UdpReceiver>();
        sistema.AddComponent<AyudaControles>();

        // ----- Tres macetas iguales (Planta 1, 2 y 3) -----
        float[] posX = { -2.8f, 0f, 2.8f };
        // Cada planta tiene su propia simulación, con pequeñas diferencias para que no sean idénticas
        int[] semillas = { 11, 22, 33 };
        float[] variacion = { 0f, 0.06f, 0.06f };
        float[] evaporacion = { 1f, 1.15f, 0.85f };
        float[] consumo = { 1f, 1.1f, 0.9f };
        var estaciones = new Estacion[3];
        var asignaciones = new UdpReceiver.Asignacion[3];
        for (int i = 0; i < 3; i++)
        {
            estaciones[i] = ConstruirEstacion(i, posX[i], matSuelo, matMaceta, matPlaca, matChip, matSonda, matCable, matHoja, matTallo, matResalte);
            var sim = estaciones[i].simulador;
            sim.receptor = receptor;
            sim.semilla = semillas[i]; sim.variacionInicial = variacion[i];
            sim.factorEvaporacion = evaporacion[i]; sim.factorConsumo = consumo[i];
            // El ESP32 "esp32-01" es la Planta 1; esp32-02 y esp32-03 quedan listos para más sensores
            asignaciones[i] = new UdpReceiver.Asignacion { idEsp32 = $"esp32-0{i + 1}", monitor = estaciones[i].monitor };
        }
        receptor.asignaciones = asignaciones;

        // ----- Tablet 3D con la pantalla de datos, junto a la Planta 1 -----
        Vector3 posTablet = new Vector3(posX[0] + 1.25f, 0f, -0.55f);
        Vector3 vistaPlanta1 = estaciones[0].centro.position + camRaton.desplazamientoPlanta
            + Quaternion.Euler(camRaton.pitchPlanta, camRaton.yawPlanta, 0f) * new Vector3(0f, 0f, -camRaton.distanciaPlanta);
        Vector3 haciaCamara = vistaPlanta1 - posTablet; haciaCamara.y = 0f;
        var (pantalla, marco) = ConstruirTablet3D(posTablet, Quaternion.LookRotation(-haciaCamara.normalized));
        var tablet = sistema.AddComponent<PantallaTablet>();
        tablet.estaciones = estaciones;
        tablet.receptor = receptor;
        tablet.pantalla = pantalla;
        camRaton.pantallaTablet = pantalla;
        // Tomar la tablet con la mano (se mueve el cuerpo con la pantalla)
        var mano = marco.transform.root.gameObject.AddComponent<TabletMano>();
        mano.cuerpo = marco.transform;
        mano.marco = marco;
        mano.camara = c;
        camRaton.tabletMano = mano;
        tablet.mano = mano;

        // ----- Gestor: planta seleccionada, paseo de la cámara y resaltado -----
        var gestor = sistema.AddComponent<GestorPlantas>();
        gestor.estaciones = estaciones;
        gestor.tablet = tablet;
        gestor.camara = camRaton;
        gestor.mano = mano;
        tablet.gestor = gestor;

        // Sistema de eventos: necesario para pulsar los botones de la tablet con el ratón
        var eventos = new GameObject("EventSystem");
        eventos.AddComponent<UnityEngine.EventSystems.EventSystem>();
        eventos.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

        // ----- Guardar -----
        EditorSceneManager.SaveScene(escena, RutaEscena);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(RutaEscena, true) };
        AssetDatabase.SaveAssets();
        Debug.Log($"[SueloSim] Escena guardada en {RutaEscena}");
    }

    /// <summary>Planta con primitivas: tallo en dos partes y 4 pares de hojas.</summary>
    static PlantaSalud ConstruirPlanta(Transform padre, Vector3 pos, Material matHoja, Material matTallo)
    {
        var raiz = new GameObject("Planta");
        raiz.transform.SetParent(padre, false);
        raiz.transform.localPosition = pos;
        raiz.transform.localScale = Vector3.one * 1.6f;
        var salud = raiz.AddComponent<PlantaSalud>();

        // Tallo: base fija + parte superior que se dobla
        var talloBase = Cilindro("Tallo base", raiz.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.035f, 0.08f, 0.035f), matTallo);
        var pivoteSup = new GameObject("Pivote superior").transform;
        pivoteSup.SetParent(raiz.transform, false);
        pivoteSup.localPosition = new Vector3(0f, 0.16f, 0f);
        var talloSup = Cilindro("Tallo superior", pivoteSup, new Vector3(0f, 0.11f, 0f), new Vector3(0.026f, 0.11f, 0.026f), matTallo);

        var hojas = new System.Collections.Generic.List<PlantaSalud.Hoja>();
        // (padre, altura, yaw del par, tamaño, inclinación, inferior)
        void Par(Transform p, float y, float yaw, float tam, float pitch, bool inferior, bool laciaA, bool laciaB)
        {
            hojas.Add(CrearHoja(p, y, yaw, tam, pitch, inferior, laciaA, matHoja));
            hojas.Add(CrearHoja(p, y, yaw + 180f, tam, pitch, inferior, laciaB, matHoja));
        }
        Par(raiz.transform, 0.07f, 0f, 1.15f, -15f, true, true, false);
        Par(raiz.transform, 0.14f, 90f, 1.05f, -22f, true, false, true);
        Par(pivoteSup, 0.08f, 45f, 0.95f, -30f, false, true, false);
        Par(pivoteSup, 0.19f, 135f, 0.8f, -40f, false, false, false);

        salud.pivoteSuperior = pivoteSup;
        salud.talloBase = talloBase.GetComponent<Renderer>();
        salud.talloSuperior = talloSup.GetComponent<Renderer>();
        salud.hojas = hojas.ToArray();
        return salud;
    }

    static PlantaSalud.Hoja CrearHoja(Transform padre, float y, float yaw, float tam, float pitch, bool inferior, bool lacia, Material mat)
    {
        var pivote = new GameObject("Hoja").transform;
        pivote.SetParent(padre, false);
        pivote.localPosition = new Vector3(0f, y, 0f);
        pivote.localRotation = Quaternion.Euler(pitch, yaw, 0f);

        // Lámina: malla propia en 3 tramos (base / centro / punta), cada uno con su material
        var lamina = new GameObject("Lamina", typeof(MeshFilter), typeof(MeshRenderer));
        lamina.transform.SetParent(pivote, false);
        lamina.transform.localPosition = Vector3.zero;
        lamina.transform.localScale = new Vector3(0.075f * tam, 0.012f, 0.18f * tam);
        lamina.GetComponent<MeshFilter>().sharedMesh = MallaHoja();
        lamina.GetComponent<MeshRenderer>().sharedMaterials = new[] { mat, mat, mat };

        return new PlantaSalud.Hoja
        {
            pivote = pivote, renderer = lamina.GetComponent<Renderer>(),
            yaw = yaw, pitchBase = pitch, inferior = inferior, lacia = lacia
        };
    }

    /// <summary>
    /// Una maceta completa: caja, tierra, placa ESP32, sensor con sondas, cable, planta,
    /// etiqueta "Planta N", aro de resaltado y sus scripts (monitor, simulador, color del suelo).
    /// </summary>
    static Estacion ConstruirEstacion(int i, float x, Material matSuelo, Material matMaceta, Material matPlaca, Material matChip,
                                      Material matSonda, Material matCable, Material matHoja, Material matTallo, Material matResalte)
    {
        string nombre = $"Planta {i + 1}";
        var raiz = new GameObject(nombre);
        raiz.transform.position = new Vector3(x, 0f, 0f);

        // Maceta (caja abierta)
        var maceta = new GameObject("Maceta");
        maceta.transform.SetParent(raiz.transform, false);
        const float ancho = 1.2f, fondo = 0.8f, alto = 0.5f, pared = 0.05f;
        Cubo("Base", maceta.transform, new Vector3(0f, pared / 2f, 0f), new Vector3(ancho, pared, fondo), matMaceta);
        Cubo("Pared delantera", maceta.transform, new Vector3(0f, alto / 2f, fondo / 2f - pared / 2f), new Vector3(ancho, alto, pared), matMaceta);
        Cubo("Pared trasera", maceta.transform, new Vector3(0f, alto / 2f, -fondo / 2f + pared / 2f), new Vector3(ancho, alto, pared), matMaceta);
        Cubo("Pared izquierda", maceta.transform, new Vector3(-ancho / 2f + pared / 2f, alto / 2f, 0f), new Vector3(pared, alto, fondo - 2 * pared), matMaceta);
        Cubo("Pared derecha", maceta.transform, new Vector3(ancho / 2f - pared / 2f, alto / 2f, 0f), new Vector3(pared, alto, fondo - 2 * pared), matMaceta);

        // Tierra
        float altoTierra = alto - 0.08f;
        var tierra = Cubo("Tierra", maceta.transform,
            new Vector3(0f, pared + (altoTierra - pared) / 2f, 0f),
            new Vector3(ancho - 2 * pared, altoTierra - pared, fondo - 2 * pared), matSuelo);
        float superficie = altoTierra;

        // Etiqueta en la cara de la maceta que da a la cámara
        EtiquetaUI("Etiqueta", raiz.transform, new Vector3(0f, 0.27f, -fondo / 2f - 0.004f), Quaternion.identity, nombre, 0.2f);

        // Aro de luz bajo la maceta (se ve solo en la planta seleccionada)
        var aro = Cilindro("Resalte", raiz.transform, new Vector3(0f, 0.004f, 0f), new Vector3(1.7f, 0.004f, 1.25f), matResalte);
        aro.GetComponent<Renderer>().enabled = false;

        // Placa ESP32 sobre la mesa, delante de la maceta
        var esp = new GameObject("ESP32");
        esp.transform.SetParent(raiz.transform, false);
        esp.transform.localPosition = new Vector3(0.35f, 0f, -0.75f);
        Cubo("Placa", esp.transform, new Vector3(0f, 0.012f, 0f), new Vector3(0.5f, 0.025f, 0.2f), matPlaca);
        Cubo("Módulo WiFi", esp.transform, new Vector3(0.1f, 0.035f, 0f), new Vector3(0.18f, 0.02f, 0.13f), matChip);
        Cubo("Puerto USB", esp.transform, new Vector3(-0.24f, 0.035f, 0f), new Vector3(0.04f, 0.025f, 0.07f), matSonda);
        EtiquetaUI("Etiqueta ESP32", esp.transform, new Vector3(-0.08f, 0.026f, 0f), Quaternion.Euler(90f, 0f, 0f), "ESP32", 0.05f);

        // Sensor con sondas clavadas en la tierra
        var sensor = new GameObject("Sensor 7 en 1");
        sensor.transform.SetParent(raiz.transform, false);
        sensor.transform.localPosition = new Vector3(0f, superficie, 0.05f);
        Cubo("Cabezal", sensor.transform, new Vector3(0f, 0.06f, 0f), new Vector3(0.18f, 0.08f, 0.1f), matChip);
        for (int s = 0; s < 3; s++)
        {
            var sonda = Cilindro($"Sonda {s + 1}", sensor.transform, new Vector3((s - 1) * 0.05f, -0.06f, 0f),
                                 new Vector3(0.012f, 0.1f, 0.012f), matSonda);
        }
        // Cable del sensor a la placa, por encima del borde
        Vector3 a = sensor.transform.position + new Vector3(0f, 0.08f, -0.04f);
        Vector3 borde = new Vector3(x + 0.35f * 0.6f, alto + 0.04f, -fondo / 2f);
        Vector3 b = esp.transform.position + new Vector3(0f, 0.03f, 0.1f);
        TramoCable(a, borde, matCable);
        TramoCable(borde, b, matCable);
        foreach (var cab in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (cab.name == "Cable" && cab.transform.parent == null) cab.transform.SetParent(raiz.transform, true);

        // Planta
        var planta = ConstruirPlanta(maceta.transform, new Vector3(-0.3f, superficie, -0.06f), matHoja, matTallo);

        // Centro (adonde camina la cámara)
        var centro = new GameObject("Centro").transform;
        centro.SetParent(raiz.transform, false);
        centro.localPosition = new Vector3(0f, 0.35f, 0f);

        // Scripts de esta maceta
        var monitor = raiz.AddComponent<SoilMonitor>();
        var simulador = raiz.AddComponent<SimuladorLocal>();
        simulador.monitor = monitor;
        var colorizador = raiz.AddComponent<SoilColorizer>();
        colorizador.monitor = monitor;
        colorizador.sueloRenderer = tierra.GetComponent<Renderer>();
        planta.monitor = monitor;

        var est = raiz.AddComponent<Estacion>();
        est.indice = i; est.nombre = nombre;
        est.monitor = monitor; est.simulador = simulador; est.colorizador = colorizador; est.planta = planta;
        est.centro = centro;
        est.resaltado = aro.GetComponent<Renderer>();
        return est;
    }

    /// <summary>
    /// Tablet hecha con primitivas: cuerpo negro con esquinas redondeadas, cámara frontal,
    /// soporte inclinado y un punto "Pantalla" donde se coloca el Canvas de datos.
    /// Devuelve la pantalla y el colisionador del marco (doble clic = acercarse).
    /// </summary>
    static (Transform pantalla, Collider marco) ConstruirTablet3D(Vector3 pos, Quaternion rot)
    {
        var matCuerpo = CrearMaterial("TabletCuerpo", new Color(0.06f, 0.06f, 0.07f), 0.75f, 0.3f);
        var matSoporte = CrearMaterial("TabletSoporte", new Color(0.55f, 0.56f, 0.6f), 0.5f, 0.8f);
        var matCamara = CrearMaterial("TabletCamara", new Color(0.05f, 0.08f, 0.15f), 0.9f, 0.2f);

        var raiz = new GameObject("Tablet");
        raiz.transform.SetPositionAndRotation(pos, rot);

        // Soporte: base y pata trasera
        Cubo("Soporte base", raiz.transform, new Vector3(0f, 0.01f, 0.04f), new Vector3(0.3f, 0.02f, 0.2f), matSoporte);
        var pata = Cubo("Soporte pata", raiz.transform, new Vector3(0f, 0.15f, 0.12f), new Vector3(0.06f, 0.3f, 0.015f), matSoporte);
        pata.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
        Cubo("Soporte tope", raiz.transform, new Vector3(0f, 0.03f, -0.035f), new Vector3(0.3f, 0.025f, 0.02f), matSoporte);

        // Cuerpo, inclinado hacia atrás
        const float ancho = 0.76f, alto = 0.5f, grosor = 0.022f, radio = 0.03f;
        var cuerpo = new GameObject("Cuerpo").transform;
        cuerpo.SetParent(raiz.transform, false);
        cuerpo.localPosition = new Vector3(0f, 0.02f + alto / 2f * Mathf.Cos(12f * Mathf.Deg2Rad), 0f);
        cuerpo.localRotation = Quaternion.Euler(12f, 0f, 0f);
        // Rectángulo redondeado: dos cubos en cruz + 4 cilindros en las esquinas
        Cubo("Marco H", cuerpo, Vector3.zero, new Vector3(ancho - 2 * radio, alto, grosor), matCuerpo);
        Cubo("Marco V", cuerpo, Vector3.zero, new Vector3(ancho, alto - 2 * radio, grosor), matCuerpo);
        foreach (var (sx, sy) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
        {
            var esquina = Cilindro("Esquina", cuerpo, new Vector3(sx * (ancho / 2 - radio), sy * (alto / 2 - radio), 0f),
                                   new Vector3(2 * radio, grosor / 2f, 2 * radio), matCuerpo);
            esquina.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        foreach (var c in cuerpo.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var marco = cuerpo.gameObject.AddComponent<BoxCollider>();
        marco.size = new Vector3(ancho, alto, grosor);

        // Cámara frontal
        var camara = Cilindro("Camara frontal", cuerpo, new Vector3(0f, alto / 2f - 0.019f, -grosor / 2f - 0.0005f),
                              new Vector3(0.012f, 0.001f, 0.012f), matCamara);
        camara.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        // Pantalla: justo delante del cuerpo (el Canvas se crea al arrancar)
        var pantalla = new GameObject("Pantalla").transform;
        pantalla.SetParent(cuerpo, false);
        pantalla.localPosition = new Vector3(0f, -0.004f, -grosor / 2f - 0.001f);
        return (pantalla, marco);
    }

    static Mesh mallaHoja;

    /// <summary>
    /// Malla de hoja en coordenadas unitarias: largo de z = 0 (unión con el tallo) a z = 1 (punta),
    /// ancho x en [-0.5, 0.5] y grosor y en [-0.5, 0.5]. Tiene 3 submallas por tramos de largo:
    /// 0 = base (0-40 %), 1 = centro (40-70 %), 2 = punta (70-100 %).
    /// </summary>
    public static Mesh MallaHoja()
    {
        const string ruta = "Assets/Materials/HojaMalla.asset";
        if (mallaHoja != null) return mallaHoja;
        var existente = AssetDatabase.LoadAssetAtPath<Mesh>(ruta);
        if (existente != null) AssetDatabase.DeleteAsset(ruta);

        const int nu = 10, nv = 30;   // divisiones a lo ancho y a lo largo
        var vertices = new System.Collections.Generic.List<Vector3>();
        var tris = new[] { new System.Collections.Generic.List<int>(), new System.Collections.Generic.List<int>(), new System.Collections.Generic.List<int>() };
        // Cortes exactos en 0.4 y 0.7 para que los tramos no se mezclen
        var vs = new System.Collections.Generic.List<float>();
        for (int j = 0; j <= nv; j++) vs.Add(j / (float)nv);
        vs.Add(0.4f); vs.Add(0.7f);
        vs = vs.Distinct().OrderBy(v => v).ToList();

        for (int cara = 0; cara < 2; cara++)          // 0 = haz (arriba), 1 = envés (abajo)
        {
            int inicio = vertices.Count;
            foreach (float v in vs)
            {
                float ancho = 0.5f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp(v, 0.001f, 1f))), 0.75f)  /* Max: sin(π) puede dar -1e-8 y Pow daría NaN */ * (1f - 0.2f * v);
                for (int i = 0; i <= nu; i++)
                {
                    float u = (i / (float)nu) * 2f - 1f;          // -1..1
                    float x = u * ancho;
                    float grosor = 0.5f * (1f - u * u) * (ancho / 0.5f);
                    float y = (cara == 0 ? grosor : -grosor) + 0.8f * (1f - u * u) * ancho; // ligera curva
                    vertices.Add(new Vector3(x, y, v));
                }
            }
            for (int j = 0; j < vs.Count - 1; j++)
            {
                float medio = (vs[j] + vs[j + 1]) * 0.5f;
                int tramo = medio < 0.4f ? 0 : medio < 0.7f ? 1 : 2;
                for (int i = 0; i < nu; i++)
                {
                    int a0 = inicio + j * (nu + 1) + i, a1 = a0 + 1, b0 = a0 + nu + 1, b1 = b0 + 1;
                    if (cara == 0) tris[tramo].AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                    else tris[tramo].AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                }
            }
        }

        var m = new Mesh { name = "HojaMalla" };
        m.SetVertices(vertices);
        m.subMeshCount = 3;
        for (int t = 0; t < 3; t++) m.SetTriangles(tris[t], t);
        m.RecalculateNormals();
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, ruta);
        mallaHoja = m;
        return m;
    }

    static GameObject Cilindro(string nombre, Transform padre, Vector3 posLocal, Vector3 escala, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = nombre;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(padre, false);
        go.transform.localPosition = posLocal;
        go.transform.localScale = escala;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static void TramoCable(Vector3 a, Vector3 b, Material mat)
    {
        var cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cable.name = "Cable";
        Object.DestroyImmediate(cable.GetComponent<Collider>());
        cable.transform.position = (a + b) / 2f;
        cable.transform.up = (b - a).normalized;
        cable.transform.localScale = new Vector3(0.012f, (b - a).magnitude / 2f, 0.012f);
        cable.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Material CrearMaterial(string nombre, Color color, float suavidad, float metalico)
    {
        string ruta = $"{CarpetaMateriales}/{nombre}.mat";
        var existente = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (existente != null) AssetDatabase.DeleteAsset(ruta);

        var shader = Shader.Find("Standard");
        var mat = new Material(shader) { color = color };
        mat.SetFloat("_Glossiness", suavidad);
        mat.SetFloat("_Metallic", metalico);
        AssetDatabase.CreateAsset(mat, ruta);
        return mat;
    }

    static GameObject Cubo(string nombre, Transform padre, Vector3 posLocal, Vector3 escala, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nombre;
        if (padre != null) go.transform.SetParent(padre, false);
        go.transform.localPosition = posLocal;
        go.transform.localScale = escala;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    /// <summary>
    /// Texto en el mundo hecho con un Canvas pequeño (UGUI). A diferencia de TextMesh,
    /// respeta la profundidad: no se ve a través de la tablet ni de otros objetos.
    /// </summary>
    static void EtiquetaUI(string nombre, Transform padre, Vector3 posLocal, Quaternion rotLocal, string texto, float altoMetros)
    {
        var go = new GameObject(nombre, typeof(Canvas));
        var rt = (RectTransform)go.transform;
        rt.SetParent(padre, false);
        rt.localPosition = posLocal;
        rt.localRotation = rotLocal;
        rt.sizeDelta = new Vector2(600f, 100f);
        rt.localScale = Vector3.one * (altoMetros / 100f);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

        var txt = new GameObject("Texto", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Text));
        var rtt = (RectTransform)txt.transform;
        rtt.SetParent(rt, false);
        rtt.anchorMin = Vector2.zero; rtt.anchorMax = Vector2.one;
        rtt.offsetMin = Vector2.zero; rtt.offsetMax = Vector2.zero;
        var t = txt.GetComponent<UnityEngine.UI.Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = texto;
        t.fontSize = 80;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
    }
}
