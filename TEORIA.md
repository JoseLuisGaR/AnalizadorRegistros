# Análisis teórico de los algoritmos de OrdenamientoBench

Notación: *n* = número de registros, lg = log₂, *k* = base de Radix (10), *d* = dígitos de la clave máxima,
*r* = corridas ascendentes iniciales, *I* = número de inversiones (pares *i < j* con *a[i] > a[j]*).

Los datos del banco son enteros uniformes en [0, 999 999] con semilla fija. Las tres condiciones se preparan
**fuera del cronómetro** (`Array.Sort` y `Array.Reverse`) y cada salida se compara elemento a elemento contra la
referencia de `Array.Sort`.

## 0. Cota inferior de referencia

Todo ordenamiento **por comparaciones** es un árbol de decisión binario con al menos *n!* hojas, por lo que su altura
(peor caso) y su profundidad media son ≥ ⌈lg n!⌉. Por Stirling, lg n! = n lg n − n lg e + O(lg n) ≈ n lg n − 1.443 n.
Para n = 100 000: lg n! ≈ 1.52 × 10⁶ comparaciones. Burbuja, Quicksort, ShellSort y los métodos de mezcla están
sujetos a esta cota; **Radix no** (no compara claves: indexa por dígitos).

## 1. Burbuja (con bandera de intercambio)

Pasada *p* (0-indexada): compara las posiciones 0…n−2−p; termina si una pasada no intercambia nada.
Cada intercambio adyacente elimina **exactamente una** inversión, así que #intercambios = *I*.

| Condición | Comparaciones | Intercambios | Orden |
|---|---|---|---|
| Ordenado | n − 1 (una pasada, bandera = falso) | 0 | Θ(n) |
| Inverso | Σₚ (n−1−p) = n(n−1)/2 | I = n(n−1)/2 (menos los pares iguales) | Θ(n²) |
| Aleatorio | ≈ n²/2 − O(n^{3/2}) | E[I] = n(n−1)/4 | Θ(n²) |

En el caso aleatorio el número de pasadas es 1 + máx. desplazamiento a la izquierda de un elemento, cuya esperanza es
n − √(πn/2) + O(1); por eso las comparaciones son prácticamente las mismas que en el inverso.

**Por qué el aleatorio es más lento que el inverso aunque haga la mitad de intercambios:** en el inverso la condición
`a[j] > a[j+1]` es *siempre* verdadera y el predictor de saltos acierta ~100 %; en el aleatorio es verdadera con
probabilidad que decae de ½ hacia 0 a lo largo de la pasada y el predictor falla con frecuencia (≈ 15–20 ciclos por
fallo). Además, con n = 100 000 el arreglo (400 KB) excede L2 y cada pasada recorre memoria L3: la razón empírica
T(100k)/T(10k) suele quedar algo por encima del 100 que predice n².

## 2. Quicksort (Hoare, pivote central, recursión sobre la parte menor)

Recurrencia: T(n) = T(q) + T(n − q) + Θ(n), donde la partición de Hoare hace ≈ n comparaciones.

* **Ordenado:** el elemento central es exactamente la mediana ⇒ q = n/2 siempre ⇒ T(n) = 2T(n/2) + Θ(n) = Θ(n lg n).
  Además los índices *i* y *j* se detienen en el pivote sin intercambiar: 0 intercambios. Es el caso más rápido.
* **Inverso:** también parte en mitades exactas. La primera partición intercambia los pares simétricos
  (a[izq+t] ↔ a[der−t]), lo que deja **todo el arreglo ordenado**; el resto del trabajo es idéntico al caso ordenado
  más n/2 intercambios. Θ(n lg n).
* **Aleatorio:** el pivote es un elemento al azar. Comparaciones esperadas C(n) = 2(n+1)H_n − 4n ≈ 2n ln n ≈ 1.39 n lg n
  (39 % sobre la cota óptima), intercambios ≈ n ln n / 3 con Hoare. Θ(n lg n) esperado; el factor de 3–5× respecto al
  ordenado se explica por las particiones desbalanceadas, los intercambios y los fallos de predicción
  (el resultado de cada comparación es impredecible).
* **Peor caso:** sigue siendo Θ(n²) para entradas adversarias construidas contra el pivote central; no ocurre en
  ninguna de las tres condiciones del banco. Recurrir sobre la mitad menor acota la pila a ⌊lg n⌋ ≈ 16 marcos para
  n = 100 000 (sin esa técnica, el peor caso desbordaría la pila).

## 3. ShellSort (secuencia de Knuth h = (3ᵗ − 1)/2: 1, 4, 13, 40, …)

Para n = 100 000 se usan t = 10 incrementos (1 … 29 524). Cada pasada es inserción directa con salto *h*.

* **Ordenado:** cada pasada hace n − h comparaciones y 0 movimientos ⇒ Σ(n − h) ≈ n·t con t = ⌊log₃(2n/3)⌋ + 1
  ⇒ Θ(n log n).
* **Inverso:** la primera pasada con h grande invierte bloques completos y deja el arreglo con muy pocas inversiones
  para las pasadas siguientes; empíricamente cuesta ≈ 1.5–2× el caso ordenado y escala como n log n.
* **Aleatorio:** peor caso demostrado O(n^{3/2}) para esta secuencia (Pratt/Knuth); el caso medio no tiene fórmula
  cerrada, las mediciones clásicas lo sitúan cerca de n^{1.25}. En el rango 10⁴–10⁵ n^{1.25} (razón 17.8) y n lg n
  (razón 12.5) son difíciles de distinguir; razones observadas de ≈ 12–14 indican un exponente efectivo ≈ 1.1–1.15.
  Es Θ(n^{1+ε}): mucho mejor que Burbuja, peor que Quicksort por el mayor número de movimientos.

## 4. Radix Sort LSD base 10

Pasadas: d = ⌊log₁₀ máx⌋ + 1 = 6 (con n ≥ 10 000 uniforme en [0, 999 999], P(máx < 100 000) = 0.1ⁿ ≈ 0).
Cada pasada: conteo (n), prefijos (k = 10), distribución estable de derecha a izquierda (n), copia (n).

T(n) = d·(3n + k) = Θ(d(n + k)) = **Θ(n)** para d fijo, **independiente del orden inicial**: no hay comparaciones entre
claves ni ramas dependientes de los datos, por eso los tiempos de las tres condiciones son prácticamente iguales.
La corrección de LSD se demuestra por inducción: tras la pasada *i* los datos están ordenados por los *i* dígitos menos
significativos, porque la distribución es **estable** (de ahí el recorrido de derecha a izquierda). Memoria Θ(n + k).
Su costo real está dominado por la distribución, que escribe en posiciones dispersas (fallos de caché), y por las
divisiones `a[i] / exp`. Solo admite claves no negativas (se valida y se rechaza lo demás).

## 5. Métodos externos (costo en transferencias de registros)

En memoria externa el costo relevante es el número de registros leídos y escritos (E/S secuencial), no las
comparaciones. Sea *n* registros de *b* bytes.

### Intercalación (dos bloques)
Lee *n* y escribe *n* (dos mitades ordenadas en memoria con Quicksort) + intercala: lee *n*, escribe *n*.
E/S = 4n registros en **todas** las condiciones; CPU = 2·(n/2) lg(n/2) + n = Θ(n lg n).
Ordenado e inverso son más rápidos solo porque el Quicksort interno lo es (sección 2). La intercalación de dos
archivos ordenados de tamaños *n₁*, *n₂* hace ≤ n₁ + n₂ − 1 comparaciones y es estable. Requiere memoria n/2.

### Mezcla directa
Pasadas p = ⌈lg n⌉: **14, 16 y 17** para 10k, 50k y 100k (el programa las informa y la autoprueba las verifica).
Cada pasada distribuye (lee n, escribe n) y mezcla (lee n, escribe n) ⇒ E/S = 4n⌈lg n⌉ registros
(≈ 6.8 × 10⁶ transferencias, 27 MB, para n = 100 000) **en cualquier condición**: la distribución en bloques de
longitud 2^i ignora el orden existente. Solo cambia el número de comparaciones de la mezcla (con datos ordenados un
bloque se agota sin alternar, ≈ la mitad de comparaciones), por eso los tres tiempos son muy parecidos.
Θ(n lg n) en mejor, medio y peor caso.

### Mezcla natural
Cada pasada reparte las corridas alternadamente y las mezcla por pares: r → ≤ ⌈r/2⌉ (puede ser menor porque dos
corridas consecutivas en el mismo archivo pueden fusionarse). Pasadas de mezcla ≤ ⌈lg r⌉, más una pasada final de
distribución que detecta r = 1.

* **Ordenado:** r = 1 ⇒ 0 mezclas, una sola lectura y escritura ⇒ **Θ(n)**. Es el único método externo que aprovecha
  el orden previo; por eso es órdenes de magnitud más rápido que Mezcla directa en este caso.
* **Aleatorio:** una posición inicia corrida si a[i] < a[i−1], con probabilidad ½ ⇒ E[r] = (n + 1)/2
  ⇒ ⌈lg r⌉ = ⌈lg n⌉ − 1: **13, 15 y 16** pasadas, una menos que Mezcla directa.
* **Inverso:** cada descenso estricto inicia corrida; solo los valores repetidos adyacentes comparten corrida.
  Con n valores tomados de 10⁶ posibles, r ≈ número de valores distintos = 10⁶(1 − e^{−n/10⁶}) ≈ 95 163 para
  n = 100 000 ⇒ ⌈lg r⌉ = **17** pasadas; además no hay fusiones accidentales (las corridas son descendentes entre sí).
  Es su peor caso: Θ(n lg n), igual que Mezcla directa.

### Por qué los externos crecen "menos" que n lg n entre 10k y 100k
A n = 10 000 el archivo cabe entero en la caché de páginas y los costos fijos por pasada (abrir/crear/cerrar cuatro
archivos, búferes de 64 KB) pesan proporcionalmente más; T(n) = c₀·p + c₁·n·p con c₀ no despreciable hace que la razón
observada quede por debajo de la teórica 12.1. Con n creciente el término c₁·n·p domina y la razón converge al modelo.
Los externos incluyen E/S de disco: compárelos entre sí y contra su modelo, no 1 a 1 con los internos.

## 6. Resumen

| Algoritmo | Aleatorio | Ordenado | Inverso | Estable | Memoria extra |
|---|---|---|---|---|---|
| Burbuja | Θ(n²) | **Θ(n)** | Θ(n²) | Sí | O(1) |
| Quicksort (Hoare, pivote central) | Θ(n lg n) esperado | Θ(n lg n), 0 intercambios | Θ(n lg n) | No | O(lg n) pila |
| ShellSort (Knuth) | O(n^{3/2}), ≈ n^{1.25} | Θ(n log n) | Θ(n log n) | No | O(1) |
| Radix LSD base 10 | Θ(d(n+k)) | Θ(d(n+k)) | Θ(d(n+k)) | Sí | Θ(n + k) |
| Intercalación (2 bloques) | Θ(n lg n) CPU, 4n E/S | igual | igual | Sí* | n/2 en RAM |
| Mezcla directa | Θ(n lg n), 4n⌈lg n⌉ E/S | igual | igual | Sí | O(1) + disco 2n |
| Mezcla natural | Θ(n lg r) | **Θ(n)** | Θ(n lg n) | Sí* | O(1) + disco 2n |

\* En las aplicaciones cada registro externo se guarda como `(clave << 32) | índice_original` (8 bytes): el orden por
clave se vuelve total y por tanto el resultado es estable aunque el Quicksort interno de la intercalación no lo sea.

## 7. Cómo validar estas predicciones en su equipo

Abra la pestaña **Banco de pruebas** de la aplicación y pulse **Ejecutar banco de pruebas** (valores por omisión:
n = 10 000, 50 000 y 100 000; 3 repeticiones; semilla 20251103). **Exportar CSV…** guarda los resultados.

La tabla final del registro de operaciones muestra, por condición, la razón observada **T(100k)/T(10k)** junto a la razón teórica del modelo
(n² → 100, n lg n → 12.5, n → 10, n⌈lg n⌉ → 12.1). Ejecute siempre en *Release* y sin depurador.
