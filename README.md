# InventoryHub — Aplicación full-stack de inventario con Blazor y ASP.NET Core

Aplicación de pila completa que integra un front-end **Blazor WebAssembly** con un
back-end **ASP.NET Core Minimal API**, con contratos JSON compartidos, manejo de
errores unificado y optimización de rendimiento por caché en dos niveles.

## Arquitectura

```
InventoryHub.Client  (Blazor WASM, puerto 5002)
        │  HTTP + JSON  ─────────────►  InventoryHub.Server (Minimal API, puerto 5001)
        │                                        │
        └──────────► InventoryHub.Shared ◄───────┘
                     (contratos JSON compartidos)
```

El proyecto **Shared** es la pieza clave de la integración: cliente y servidor
compilan contra las **mismas clases** y las **mismas opciones de serialización**.
Un cambio de contrato rompe la compilación en lugar de fallar en tiempo de
ejecución con campos en `null`.

## Ejecutar

```bash
# Terminal 1 — back-end
dotnet run --project InventoryHub.Server --urls http://localhost:5001

# Terminal 2 — front-end
dotnet run --project InventoryHub.Client --urls http://localhost:5002
```

## Estructura JSON

Todas las respuestas usan el mismo envoltorio `ApiResponse<T>`, así el cliente
distingue éxito de error sin inspeccionar el código HTTP a mano:

```json
{
  "success": true,
  "data": [
    {
      "id": 1,
      "sku": "SKU-1001",
      "name": "Laptop Pro 14\"",
      "price": 21500.0,
      "stock": 12,
      "category": { "id": 3, "name": "Cómputo" },
      "supplier": {
        "id": 1,
        "name": "TechSupply México",
        "country": "México",
        "leadTimeDays": 5
      },
      "status": "Disponible",
      "totalValue": 258000.0
    }
  ],
  "meta": { "count": 8, "generatedAt": "2026-07-20T16:51:00Z", "fromCache": true }
}
```

Y los errores mantienen exactamente la misma forma:

```json
{
  "success": false,
  "error": { "code": "NO_ENCONTRADO", "message": "No existe un producto con id 9999." },
  "meta": { "count": 0, "generatedAt": "2026-07-20T16:51:00Z", "fromCache": false }
}
```

Decisiones de diseño del JSON:

- **Objetos anidados, no planos.** `category` y `supplier` viajan dentro de cada
  producto, así el front-end pinta la tabla completa con **una** llamada en vez de
  N+1.
- **Enums como texto** (`"status": "Disponible"`), no como número. Un `0` crudo
  obligaría al cliente a conocer el orden de declaración del enum.
- **`status` y `totalValue` se calculan en el servidor.** Si cada cliente aplicara
  su propio umbral de "stock bajo", la misma cifra se vería distinta en cada pantalla.
- **`camelCase` y omisión de nulos**, definidos una sola vez en `JsonDefaults`.

## Endpoints

| Método | Ruta | Descripción |
|---|---|---|
| `GET` | `/api/productlist` | Catálogo completo con ETag y `Cache-Control` |
| `GET` | `/api/productlist/{id}` | Un producto; `404` con código `NO_ENCONTRADO` |
| `GET` | `/api/productlist/categoria/{id}` | Productos por categoría |
| `GET` | `/health` | Estado del servicio |

## Problemas de integración resueltos

| Problema | Síntoma | Solución |
|---|---|---|
| **CORS** | El navegador bloqueaba la respuesta aunque la API devolvía `200` | Política CORS con el origen del cliente en `Program.cs` |
| **ETag invisible al cliente** | El JavaScript no podía leer la cabecera pese a que el servidor la enviaba | `WithExposedHeaders("ETag")`: por defecto el navegador solo expone 7 cabeceras |
| **Desajuste de nombres JSON** | Objetos deserializados con todos los campos en `null` | Opciones de serialización compartidas en el proyecto `Shared` |
| **Enums numéricos** | El cliente recibía `0` y `2` sin saber qué significaban | `JsonStringEnumConverter` en ambos lados |
| **`NullReferenceException` en el componente** | Una respuesta `200` con cuerpo vacío deserializa a `null` | Comprobación explícita de `payload is null` antes de usarlo |
| **Errores en dos formatos** | Las excepciones devolvían HTML de ASP.NET; los errores controlados, JSON | Middleware que convierte toda excepción al mismo envoltorio |
| **URL del back-end incrustada** | Cambiar de entorno obligaba a recompilar | `ApiBaseUrl` leída de `appsettings.json` del cliente |

## Optimización de rendimiento

**Servidor:**
- **Caché en memoria** (`IMemoryCache`, 60 s) sobre el catálogo, con `SizeLimit`
  para que no crezca sin control.
- **ETag + `304 Not Modified`**: si el cliente ya tiene esa versión, no se
  retransmite el cuerpo.
- **`Cache-Control: public, max-age=60`**: el navegador evita la petición entera.
- **Compresión de respuesta** habilitada para `application/json`.

**Cliente:**
- Caché de 30 s en `ProductApiClient`, con botón de **Actualizar** que la ignora.
- `HttpClient` tipado y reutilizado vía `AddHttpClient` en lugar de instanciarlo
  por componente.
- `@key` en las filas de la tabla para que Blazor reutilice el DOM.

**Medición real** (`curl` contra el servidor en ejecución):

| Llamada | Tiempo |
|---|---|
| Primera (sin caché) | **396 ms** |
| Segunda (desde caché) | **5 ms** |
| Tercera (con `If-None-Match`) | **304**, sin cuerpo |

## Pruebas

```bash
dotnet test
```

**17 pruebas de integración** que levantan la API completa con
`WebApplicationFactory` y la consumen con las mismas opciones JSON del cliente:

- **Estructura JSON** — envoltorio `ApiResponse`, `camelCase`, objetos anidados,
  enums como texto, deserialización sin pérdida de campos y cálculo de `status`
  en el servidor.
- **Errores** — `404` con código de error, categoría vacía, ruta no coincidente.
- **Rendimiento** — `FromCache` en la segunda llamada, presencia de `ETag` y
  `Cache-Control`, `304` con `If-None-Match` y cuerpo vacío, y comparación de
  tiempos frío contra caliente.
- **CORS** — preflight autorizado, origen no autorizado sin cabeceras, `ETag`
  expuesto al navegador.

## Resumen: cómo ayudó la asistencia de IA en cada paso

**Diseño de la integración.** La propuesta inicial era duplicar las clases de
modelo en cliente y servidor. La IA señaló que eso garantiza deriva del contrato
—alguien renombra un campo de un lado y el otro falla en silencio con `null`— y
sugirió el proyecto `Shared` con las opciones de serialización centralizadas.
Fue la decisión que más problemas evitó después.

**Generación del código de integración.** Generó el cliente HTTP tipado con
deserialización a `ApiResponse<T>`, y sobre todo el bloque `catch` que distingue
`HttpRequestException` (back-end caído o CORS bloqueando) de `TaskCanceledException`
(timeout) y de `NotSupportedException` (formato inesperado). Cada uno produce un
mensaje distinto para el usuario en lugar de un "error" genérico.

**Depuración de problemas de integración.** Aquí fue donde más aportó. El caso más
difícil de diagnosticar fue el del **ETag invisible**: el servidor enviaba la
cabecera y `curl` la mostraba, pero el cliente no la veía. La causa es que CORS
solo expone siete cabeceras por defecto y el resto requiere
`Access-Control-Expose-Headers` — algo que no aparece en el mensaje de error del
navegador. También detectó que una respuesta `200` con cuerpo vacío deserializa a
`null` sin lanzar excepción, lo que producía un `NullReferenceException` más
adelante, lejos de la causa real.

**Estructuración del JSON.** Recomendó anidar `category` y `supplier` dentro del
producto en vez de devolver solo sus identificadores, eliminando el problema N+1
en el front-end. Y propuso mover el cálculo de `status` y `totalValue` al
servidor, con el argumento de que la lógica duplicada en cada cliente termina
divergiendo.

**Optimización.** Sugirió los tres niveles de caché en cadena —memoria del
servidor, `ETag` con `304`, y `Cache-Control` en el navegador—, señalando que cada
uno ataca un costo distinto: el cómputo, el ancho de banda y la petición misma.
También recomendó `AddHttpClient` en lugar de instanciar `HttpClient` por
componente, y limitar el tamaño de la caché con `SizeLimit` para que no crezca sin
control.

**Verificación.** Las pruebas fueron útiles precisamente por ejercitar el pipeline
real y no las clases sueltas: la de CORS con origen no autorizado y la de `304`
con cuerpo vacío comprueban comportamiento del framework que es fácil configurar
mal y difícil de notar a simple vista.
