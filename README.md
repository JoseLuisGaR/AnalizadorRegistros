# AnalizadorRegistros — Filtrado y análisis de registros (bitácoras)

Aplicación **Windows Forms** (.NET 8) para **filtrar y analizar bitácoras (logs)**: ordenar por tiempo o latencia, filtrar por nivel/servicio/rango, calcular percentiles de latencia y fusionar bitácoras por tiempo. Toda la ordenación se hace con los siete algoritmos analizados en la biblioteca común OrdenamientoBench (carpeta `Algoritmos/`). La misma ventana incluye el banco de pruebas de los 7 algoritmos y la autoprueba de corrección.

## Requisitos
- Windows 10/11 con el [SDK de .NET 8](https://dotnet.microsoft.com/download) (o superior con el runtime 8 instalado).
- Opcional: Visual Studio 2022 con la carga de trabajo «Desarrollo de escritorio de .NET».

## Compilar y ejecutar
```
cd AnalizadorRegistros
dotnet build -c Release
dotnet run -c Release
```
En Visual Studio: abrir `AnalizadorRegistros.csproj`, elegir la configuración **Release** y ejecutar con **Ctrl+F5** (sin depurador).

## Pestañas de la ventana
| Pestaña | Qué hace | Algoritmo por omisión |
|---|---|---|
| **Bitácora** | Genera una bitácora casi ordenada por tiempo (entradas, semilla, desorden, inicio) o abre un CSV; informa cuántas **corridas ordenadas** tiene. *Guardar CSV…* la escribe en disco. | — |
| **Ordenar** | Ordena una copia por tiempo, latencia, código, nivel o servicio, ascendente o descendente; muestra tiempo, pasadas sobre disco y corridas. | Mezcla natural |
| **Filtrar** | Filtra por niveles, servicios, código mínimo, latencia mínima y rango de fechas, y ordena el resultado. | Radix (por latencia, desc.) |
| **Percentiles** | p50/p90/p95/p99/máx de latencia, global o por servicio (método del rango más cercano, P_p = x₍⌈p·n/100⌉₎). | Radix |
| **Fusionar** | Une dos bitácoras por tiempo con la intercalación externa Θ(n+m); si alguna no está ordenada, primero la ordena con un algoritmo externo. | Mezcla natural |
| **Banco de pruebas** | 7 algoritmos × tamaños × (aleatorio, ordenado, inverso); tabla de resultados, gráfica logarítmica y *Exportar CSV…*. | los 7 |
| **Autoprueba** | Pruebas de corrección de los 7 algoritmos (141 verificaciones). | los 7 |

Debajo de las pestañas, el **registro de operaciones** guarda cada resultado con su hora; las operaciones largas se ejecutan en segundo plano y la ventana no se congela. Cada ordenamiento se **verifica** antes de mostrarse.

Las bitácoras reales están casi ordenadas por tiempo: es el caso en que Mezcla natural hace muy pocas pasadas (ver `TEORIA.md`, sección 5). Con la bitácora generada por omisión (100 000 entradas, 1 920 corridas) Mezcla natural hace 10 pasadas y Mezcla directa 17.

## Formato del CSV
`marca,nivel,servicio,codigo,latencia_ms,mensaje` — marca `AAAA-MM-DDTHH:mm:ss` (2000-01-01 a 2068-01-19, para que la clave de segundos quepa en 32 bits); nivel DEBUG/INFO/WARN/ERROR; código HTTP 100–599; latencia entera ≥ 0. Hay un ejemplo en `datos/bitacora_ejemplo.csv` (se copia junto al ejecutable). Si el archivo tiene un error, la ventana indica la línea y el campo.

## Banco de pruebas
- Genera enteros aleatorios en [0, 999 999] con semilla fija (20251103) y los prueba en **orden aleatorio, ordenado e inverso**.
- Calienta el JIT antes de medir y cronometra solo el algoritmo (`Stopwatch`); la preparación de datos y la escritura de archivos quedan fuera.
- Verifica cada salida contra `Array.Sort` (mismo tamaño, mismos valores, mismo orden).
- La tabla final del registro compara la razón observada T(n_máx)/T(n_mín) contra la razón teórica del modelo. Ver `TEORIA.md`.
- Burbuja con 100 000 registros tarda decenas de segundos por condición; por eso «Rep. Burbuja» vale 1 por omisión.
- **Mida siempre en Release y sin depurador** (la ventana avisa si no es así).
- Los algoritmos externos escriben archivos temporales. En algunos equipos el antivirus revisa con más detalle las escrituras de un `.exe` recién compilado y sus tiempos salen inflados; para medir, inicie la aplicación con
  `dotnet bin\Release\net8.0-windows\AnalizadorRegistros.dll`.

## Algoritmos (carpeta `Algoritmos/`)
| Algoritmo | Tipo | Estable* | Criterio admitido |
|---|---|---|---|
| Burbuja con bandera | Interno | Sí | cualquiera |
| Quicksort (Hoare, pivote central) | Interno | No | cualquiera |
| ShellSort (Knuth) | Interno | No | cualquiera |
| Radix LSD base 10 | Interno | Sí | numérico entero ≥ 0 |
| Intercalación de dos bloques | Externo | Sí | numérico entero |
| Mezcla directa | Externo | Sí | numérico entero |
| Mezcla natural | Externo | Sí | numérico entero |

\* Estabilidad al ordenar registros a través de `Ordenador`: los externos guardan cada registro como `(clave << 32) | índice` en un archivo temporal de 8 bytes por registro, que se borra al terminar. Por eso Radix y los externos admiten todos los criterios excepto «servicio» (texto).

## Estructura
```
AnalizadorRegistros/
├── AnalizadorRegistros.csproj  aplicación Windows Forms (net8.0-windows)
├── Program.cs                  punto de entrada
├── Interfaz/                   FormPrincipal (ventana y pestañas), TablaEntradas (tabla virtual),
│                               GraficaBarras (gráfica logarítmica), EscritorRegistro (registro de operaciones)
├── Servicios/                  Analizador: generar, ordenar, filtrar, percentiles y fusionar (sin interfaz)
├── Dominio/                    Entrada (línea de bitácora y lectura/validación del CSV)
├── Algoritmos/                 (compartido) OrdenamientoInterno, OrdenamientoExterno, Catalogo, Ordenador, Criterio
├── Banco/                      (compartido) BancoDePruebas, Autoprueba
├── Util/                       (compartido) Validacion, Csv, ErrorDeUso
├── datos/                      archivo CSV de ejemplo
└── TEORIA.md                   análisis teórico de los 7 algoritmos en las 3 condiciones
```
