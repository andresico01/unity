# esp32-sim — Sensor de suelo 7 en 1 simulado (ESP32)

Firmware para ESP32 que **simula** un sensor de suelo 7 en 1 (humedad, N, P, K, pH, temperatura y conductividad eléctrica) y envía las lecturas en JSON por **Serial** y por **UDP**, para que un proyecto de Unity las muestre.

## Qué hace

- **Tiempo acelerado:** 1 segundo real = 1 hora simulada.
- **Valores iniciales (rango ideal):** humedad 32 %, N 41 mg/kg, P 22 mg/kg, K 150 mg/kg, pH 6.5, temperatura 23 °C, EC 780 µS/cm.
- **Evolución por hora simulada:**
  - Humedad −0.5 % (evaporación)
  - N −0.15, P −0.05, K −0.2 (absorción de la planta)
  - pH casi estable
  - Temperatura con ciclo día/noche entre 14 y 30 °C (24 h)
  - La EC sube al fertilizar, baja al regar y desciende poco a poco
  - Todos los valores tienen un pequeño ruido de medida y se limitan a rangos físicos.
- **Eventos:**

  | Evento | Efecto |
  |---|---|
  | `regar` | humedad +15, EC −10 % |
  | `fertilizar` | N +20, P +10, K +60, EC +300, pH −0.1 |
  | `sobrefertilizar` | N +60, P +30, K +150, EC +1200, pH −0.3 |
  | `sequia` | humedad −20 |

  Se pueden lanzar de tres formas:
  1. **Botones** (a GND, `INPUT_PULLUP`): GPIO 12 = regar, 13 = fertilizar, 14 = sobrefertilizar, 27 = sequía.
  2. **Comandos Serial**: escribe `regar`, `fertilizar`, `sobrefertilizar` o `sequia` y pulsa Enter.
  3. **UDP**: envía `{"evento":"regar"}` al puerto **5006** del ESP32.

## Formato de los datos

Cada 2 segundos (reales) se envía por Serial y por UDP al puerto **5005**:

```json
{"id":"esp32-01","t":12.0,"humedad":26.1,"n":39.2,"p":21.4,"k":147.6,"ph":6.51,"temp":26.0,"ec":768}
```

| Campo | Significado | Unidad |
|---|---|---|
| `id` | identificador del dispositivo | — |
| `t` | horas simuladas desde el arranque | h |
| `humedad` | humedad del suelo | % |
| `n`, `p`, `k` | nitrógeno, fósforo, potasio | mg/kg |
| `ph` | pH | — |
| `temp` | temperatura del suelo | °C |
| `ec` | conductividad eléctrica | µS/cm |

## Configuración

Todo está en `include/config.h`:

- `WIFI_SSID` / `WIFI_PASSWORD`: por defecto `Wokwi-GUEST` sin contraseña (la red del simulador).
- `UDP_TARGET_HOST`: por defecto `255.255.255.255` (broadcast). Para el **gateway privado de Wokwi en VS Code** cambia a `host.wokwi.internal`, que apunta a tu propio ordenador.
- Puertos, intervalo de envío y pines de los botones.

## Compilar

Con PlatformIO Core instalado:

```bash
pio run
```

El firmware queda en `.pio/build/esp32dev/firmware.bin` (y `firmware.elf`).

## Ejecutar en Wokwi (VS Code)

1. Instala la extensión **Wokwi Simulator** en VS Code.
2. La primera vez, pulsa F1 → **Wokwi: Request a New License** (necesitas una cuenta gratuita de Wokwi; la licencia se renueva cada 30 días).
3. Compila con `pio run`.
4. Abre esta carpeta (`esp32-sim`) en VS Code y pulsa F1 → **Wokwi: Start Simulator**.
5. Verás el ESP32 con los 4 botones; el monitor serie muestra el JSON y acepta comandos.

Para que Unity reciba los datos en tu ordenador, usa `UDP_TARGET_HOST "host.wokwi.internal"` (gateway privado de la extensión de VS Code). Los comandos por Serial y los botones funcionan siempre; recibir UDP *dentro* del ESP32 simulado desde tu ordenador puede requerir la configuración de red del gateway de Wokwi.

## Pasar a un sensor real

Toda la simulación está en `src/soil_sim.h` / `src/soil_sim.cpp`. Para usar un sensor 7 en 1 real por RS485 (Modbus), sustituye ese módulo por uno que lea el sensor y devuelva la misma estructura `SoilReading`; el resto del firmware no cambia.
