# SueloSim — Visualización del sensor de suelo en Unity

Proyecto de Unity 6 (6000.3.29f1, render pipeline integrado). La escena **Main** (Mac) muestra en 3D una maceta con tierra cuyo **color cambia** según las lecturas de un sensor de suelo 7 en 1. Los datos llegan del ESP32 simulado (`../esp32-sim`) por UDP o, si no hay ESP32, de un **simulador local** dentro de Unity. Hay **tres plantas iguales** (Planta 1, 2 y 3), cada una en su maceta con su sensor y su propia simulación, y los datos se ven en una **tablet 3D**.

## Abrir y ejecutar

1. Abre **Unity Hub** → **Proyectos** → **Añadir** → **Añadir proyecto desde disco** y elige la carpeta `/Users/mac/Documents/unity/SueloSim`.
2. Ábrelo con el editor **6000.3.29f1**.
3. En la ventana *Project*, abre `Assets/Scenes/Main.unity`.
4. Pulsa **Play**.

Sin ESP32, el simulador local arranca solo y verás los valores cambiar (1 s real = 1 h simulada). Usa los botones de la esquina superior izquierda: **Regar**, **Fertilizar**, **Sobrefertilizar** y **Sequía**.

## Con el ESP32 simulado (Wokwi)

1. Arranca el ESP32 en Wokwi (ver `../esp32-sim/README.md`), con `UDP_TARGET_HOST "host.wokwi.internal"` en `config.h`.
2. Pulsa Play en Unity. Cuando lleguen datos al puerto **5005**, la fuente pasa a *"ESP32 por UDP"* y el simulador local se apaga.
3. Si el ESP32 deja de enviar durante 5 s, el simulador local vuelve a activarse y continúa desde la última lectura.
4. Con el ESP32 conectado, los botones envían `{"evento":"..."}` al puerto **5006** del ESP32. Si el ESP32 no recibe esos eventos, usa los botones de Wokwi o los comandos del monitor serie.

## Las tres plantas

- Cada maceta tiene su planta, su sensor, su placa ESP32 y su propia simulación. Empiezan casi iguales, pero cada una evapora y consume nutrientes un poco distinto, así que con el tiempo se separan.
- **Elegir planta:** pestañas **Planta 1 / 2 / 3** en la parte de arriba de la tablet (el punto de color indica su estado), o las teclas **1, 2 y 3**.
- Al elegir una, **la cámara camina** hasta ella (con un leve vaivén al andar) y un **aro de luz** marca la maceta elegida. Si la tablet estaba en su soporte, la tomas en la mano para llevarla contigo.
- La tablet pasa a mostrar los datos, las alertas y las **gráficas de esa planta** (cada planta guarda su propio historial), y los botones Regar, Fertilizar, etc. actúan **solo sobre ella**.
- **R** muestra las tres plantas a la vez.
- **ESP32:** el sensor con id `esp32-01` corresponde a la Planta 1. La tabla *Asignaciones* del componente `UdpReceiver` (objeto Sistema) ya tiene `esp32-02` y `esp32-03` para las otras dos, por si conectas más ESP32 (cada uno con su `DEVICE_ID` en `config.h`). Una planta sin ESP32 usa su simulador local.

## La tablet (pantalla de datos)

Los datos se muestran en una **tablet 3D** que está sobre la mesa, junto a la maceta, apoyada en su soporte. Su pantalla es un Canvas de Unity en el mundo (World Space) y muestra:
- una franja superior con el estado del suelo (mismo color y texto que la tierra) y el indicador de conexión ("ESP32 conectado" o "Modo simulado local");
- 7 tarjetas, cada una con su valor, un medidor con bandas rojo/amarillo/verde, su estado y una gráfica de las últimas 60 lecturas;
- las alertas, incluido el estado de la planta;
- los 4 botones (Regar, Fertilizar, Sobrefertilizar, Sequía), que se pulsan con el ratón directamente sobre la pantalla.

Pulsa **T** para acercar la cámara a la pantalla y **R** para volver a la vista inicial.

### Tomar la tablet con la mano

Pulsa **H**, el botón **Tomar** de la pantalla o haz doble clic en el marco: la tablet vuela desde su soporte hasta delante de ti (abajo a la derecha, inclinada como si la sostuvieras). Te sigue al mover la cámara, con un pequeño retraso y un leve balanceo.

Con la tablet en la mano:
- **Arrastrar con el botón izquierdo** sobre el marco o una zona vacía de la pantalla: moverla por la vista (no se sale de la pantalla).
- **Rueda** sobre la tablet, o **Mayús + rueda** en cualquier sitio: acercarla o alejarla.
- **Arrastrar con el botón derecho** sobre la tablet, o **Q / E**: girarla.
- Los botones de la pantalla siguen funcionando y no la mueven.
- **H** otra vez, o el botón **Soltar**: vuelve a su soporte.

La cámara sigue girando y haciendo zoom cuando el ratón no está sobre la tablet.

## Qué hay en la escena

- Mesa, maceta (caja abierta) y la tierra (cubo aplanado).
- Una **planta** que reacciona al suelo (ver abajo).
- Placa ESP32 (azul oscuro, con etiqueta) sobre la mesa y el sensor con 3 sondas clavadas en la tierra.
- Cámara fija y una luz direccional.
- La tablet con la pantalla de datos (ver arriba) y una línea de ayuda con los controles abajo a la izquierda.

## Cámara (solo con el ratón)

La vista está quieta y solo se mueve si interactúas (los cambios de vista son suaves):
- **Arrastrar con el botón izquierdo:** girar alrededor de la maceta.
- **Rueda:** acercar o alejar.
- **Arrastrar con el botón derecho o central:** desplazar la vista.
- **Tecla T:** acercarse a la tablet (si está en su soporte).
- **Tecla H:** tomar o soltar la tablet (ver arriba).
- **Teclas 1, 2, 3:** caminar hasta esa planta.
- **Tecla R o doble clic en el fondo:** ver las tres plantas.

La cámara no reacciona mientras el ratón está sobre la tablet, para que puedas pulsar sus botones o moverla.

## La planta

Su salud depende de la humedad y de los nutrientes. El daño por agua se acumula con el tiempo (1 s real = 1 h simulada):

| Situación | Aspecto |
|---|---|
| Humedad < 22 % | **Se marchita:** las hojas pasan a amarillo-marrón, se caen y el tallo se dobla. Tarda ~12 h en marchitarse del todo y se recupera en ~6 h al regar. |
| Humedad > 45 % | **Se pudre:** las hojas y la base del tallo se oscurecen hasta marrón-negro y brillante, y algunas hojas quedan lacias. Avanza más rápido cuanto más encharcado está y se recupera muy despacio por debajo del 40 %. |
| N < 20 | Las hojas de abajo amarillean. |
| P < 15 | Tono morado. |
| K < 80 | Bordes quemados (marrón). |
| EC > 2000 o N > 80 | Puntas quemadas (exceso de sales). |

Los problemas de agua tienen prioridad sobre los de nutrientes. El estado de la planta aparece en las alertas de la tablet.

## Colores del suelo

Gana la primera condición que se cumpla:

| Prioridad | Condición | Color |
|---|---|---|
| 1 | humedad > 45 % | marrón muy oscuro y brillante (encharcado) |
| 2 | humedad < 20 % | beige claro (seco) |
| 3 | EC > 2000 o N > 80 | costra blanquecina |
| 4 | pH < 5.5 / pH > 7.8 | rojizo / grisáceo |
| 5 | N < 20 | amarillento |
| 6 | P < 15 | violáceo |
| 7 | K < 80 | anaranjado |
| — | resto | marrón oscuro sano |

Entre el rango ideal y el límite (por ejemplo humedad 40–45 %, EC 1200–2000 o pH 5.5–6.0), el color se mezcla al 50 % con el marrón sano. El cambio es suave, de aproximadamente 1 segundo.

**Rangos ideales:** humedad 20–40 %, N 20–50, P 15–40, K 80–200 mg/kg, pH 6.0–7.0, temperatura 15–28 °C, EC 200–1200 µS/cm.

## Scripts (`Assets/Scripts`)

| Script | Función |
|---|---|
| `SoilData` | Lectura del sensor (mismos campos que el JSON del ESP32). |
| `SoilModel` | Modelo del suelo en C# con las mismas reglas que `esp32-sim/src/soil_sim.cpp`. |
| `SoilMonitor` | Guarda la última lectura y su fuente. |
| `UdpReceiver` | Escucha el puerto 5005 en un hilo de fondo y envía eventos al 5006. |
| `SimuladorLocal` | Genera datos en Unity si no llega nada del ESP32 durante 5 s. |
| `SoilColor` / `SoilColorizer` | Calculan el color del suelo y lo aplican con transición. |
| `CamaraRaton` | Cámara fija controlada con el ratón. |
| `PlantModel` / `PlantaSalud` | Salud de la planta (marchitez, podredumbre, nutrientes) y su aspecto. |
| `PantallaTablet` | Interfaz UGUI de la pantalla de la tablet 3D (Canvas en el mundo), construida por código. |
| `LineaGrafica` | Gráfica de línea UGUI propia (sin librerías). |
| `TabletMano` | Tomar la tablet con la mano: vuelo soporte ↔ mano, seguir a la cámara, moverla, acercarla y girarla. |
| `AyudaControles` | Líneas de ayuda con los controles. |
| `Estacion` | Una maceta: su monitor, simulador, color del suelo, planta y aro de resaltado. |
| `GestorPlantas` | Planta seleccionada: tablet, paseo de la cámara y resaltado (teclas 1-3). |

## Herramientas de editor (menú **SueloSim**)

- **Construir escena Main**: vuelve a generar la escena desde cero (tres macetas con su planta y su ESP32, y la tablet).
- **Probar lógica del simulador**: comprueba el modelo y los colores (resultado en la consola).
- **Abrir Main y pulsar Play**.

También en batchmode (desde la carpeta `unity`):

```bash
Editors/6000.3.29f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath SueloSim -executeMethod PruebaLogica.Ejecutar -logFile -
```
