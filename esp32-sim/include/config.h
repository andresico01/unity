#pragma once

// ===================== Configuración del dispositivo =====================

// Identificador que se envía en cada mensaje JSON
#define DEVICE_ID "esp32-01"

// ----- WiFi -----
// "Wokwi-GUEST" es la red abierta del simulador Wokwi (sin contraseña).
// Para una placa real, pon aquí el nombre y la contraseña de tu red.
#define WIFI_SSID     "Wokwi-GUEST"
#define WIFI_PASSWORD ""

// ----- UDP -----
// Destino de los datos del sensor.
// Por defecto: broadcast a toda la red local.
#define UDP_TARGET_HOST "255.255.255.255"
// Opción para el gateway privado de Wokwi en VS Code: así el ESP32 simulado
// envía los datos a tu propio ordenador (donde corre Unity).
// #define UDP_TARGET_HOST "host.wokwi.internal"

#define UDP_TARGET_PORT 5005   // Puerto donde Unity escucha los datos
#define UDP_LISTEN_PORT 5006   // Puerto donde el ESP32 recibe eventos {"evento":"regar"}

// ----- Tiempos -----
#define SEND_INTERVAL_MS 2000      // Cada cuánto se envían los datos (ms reales)
#define SIM_HOURS_PER_SECOND 1.0f  // Tiempo acelerado: 1 s real = 1 h simulada

// ----- Botones (INPUT_PULLUP, pulsado = LOW) -----
#define PIN_BTN_REGAR           12
#define PIN_BTN_FERTILIZAR      13
#define PIN_BTN_SOBREFERTILIZAR 14
#define PIN_BTN_SEQUIA          27
