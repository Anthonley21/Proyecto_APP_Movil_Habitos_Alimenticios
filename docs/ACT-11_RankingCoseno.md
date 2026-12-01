# ACT-11 · Ranking por similitud coseno

**Sprint 3 · M3: Motor.** A partir de los candidatos que dejó el filtro (ACT-10), el motor elige para cada comida
**de 3 a 5 alternativas**. Las ordena según qué tan parecida es su proporción de nutrientes a la meta de la comida
y **no repite grupo de alimentos**.

- **Entregable del plan:** "Alternativas ordenadas por similitud y desempatadas por menor costo".
- **Cambio respecto al plan:** sin precios (se quitó el vacío socioeconómico), el desempate es **la cercanía a la
  meta de energía**.
- **Además:** se corrigieron grupos de alimentos que la tabla de Ecuador pone en un lugar que confunde, se sacaron
  2 productos para bebés y el desayuno arma **combinaciones de 2 alimentos** (sección 4).
- **Resultado:** 20 perfiles × 4 comidas dan siempre entre 3 y 5 alternativas, con similitud de 0,86 o más y
  ninguna "poco parecida". Solo 2 de 80 comidas repiten grupo; antes de las combinaciones eran 8.

---

## 1. La similitud coseno

### 1.1 La idea

Cada alimento o plato se puede describir con 3 números: cuántos gramos de **proteína**, **carbohidratos** y
**grasa** tiene. Esos 3 números forman un **vector**, una flecha en un espacio de 3 ejes:

```
v = [proteína, carbohidratos, grasa]     (en gramos)
```

La meta de cada comida también es un vector. Sale del reparto 20 % / 50 % / 30 % de ACT-08. Por ejemplo, el
almuerzo del perfil del plan pide 493,5 kcal:

```
meta = [24,7 ; 61,7 ; 16,5]
```

La **similitud coseno** mide el **ángulo** entre dos flechas, no su largo:

- Si apuntan **en la misma dirección**, el ángulo es 0° y la similitud es **1**: el alimento tiene la **misma
  proporción** de nutrientes que la meta.
- Cuanto más se abre el ángulo, más baja la similitud. A 90° vale **0**: no tienen nada en común (por ejemplo,
  un alimento que es solo grasa frente a uno que es solo carbohidratos).
- Como los gramos nunca son negativos, la similitud siempre queda **entre 0 y 1**.

El **largo** de la flecha es el tamaño de la porción: el doble de comida es una flecha el doble de larga, pero
**en la misma dirección**. Por eso la similitud coseno **no depende de la cantidad, solo de la composición**.

### 1.2 La fórmula

```latex
\text{similitud}(a, m) = \cos\theta = \frac{a \cdot m}{\lVert a \rVert \, \lVert m \rVert}
= \frac{p_a p_m + c_a c_m + g_a g_m}{\sqrt{p_a^2 + c_a^2 + g_a^2}\;\sqrt{p_m^2 + c_m^2 + g_m^2}}
```

Se calcula en 3 pasos:

1. **Producto punto** (numerador): se multiplican los componentes uno a uno y se suman.
2. **Normas** (denominador): el largo de cada flecha, que es la raíz de la suma de los cuadrados.
3. **Dividir:** producto punto ÷ (norma del alimento × norma de la meta).

### 1.3 Ejemplo con el almuerzo del plan

**Meta del almuerzo:** m = [24,7 ; 61,7 ; 16,5]

- Norma: ‖m‖ = √(24,7² + 61,7² + 16,5²) = √(610,1 + 3 806,9 + 272,3) = √4 689,2 = **68,48**

**Candidato A · Sopa de Cangrejo, 1 porción (484 kcal):** a = [20,8 ; 62,5 ; 16,8]

1. Producto punto: 20,8 × 24,7 + 62,5 × 61,7 + 16,8 × 16,5 = 513,8 + 3 856,3 + 277,2 = **4 647,2**
2. Norma: ‖a‖ = √(20,8² + 62,5² + 16,8²) = √4 621,1 = **67,98**
3. Similitud = 4 647,2 ÷ (67,98 × 68,48) = 4 647,2 ÷ 4 655,3 = **0,998** (ángulo de 3,3°)

**Candidato B · Tocino de cerdo asado, 1 porción (456 kcal):** b = [31,85 ; 1,25 ; 35,95]

1. Producto punto: 31,85 × 24,7 + 1,25 × 61,7 + 35,95 × 16,5 = 786,7 + 77,1 + 593,2 = **1 457,0**
2. Norma: ‖b‖ = √2 308,4 = **48,05**
3. Similitud = 1 457,0 ÷ (48,05 × 68,48) = **0,443** (ángulo de 64°)

Las dos tienen casi la misma energía, y las dos **pasan el filtro de ACT-10**: 456 kcal está a −7,6 % de la meta,
dentro del ±10 %. Pero el tocino casi no tiene carbohidratos y tiene mucha grasa, así que su flecha apunta a otro
lado. La similitud lo deja muy abajo, y queda fuera de las alternativas porque está por debajo de 0,85.
**El filtro asegura la cantidad; la similitud asegura la composición.**

| Candidato | P / C / G (g) | kcal | Similitud | Ángulo |
|---|---|---|---|---|
| Sopa de Cangrejo | 20,8 / 62,5 / 16,8 | 484 | **0,998** | 3° |
| Chaulafán de Pollo | 22,0 / 57,5 / 21,0 | 507 | **0,996** | 5° |
| Arroz blanco precocido, 1 taza | 12,4 / 130,0 / 1,5 | 583 | 0,934 | 21° |
| Tocino de cerdo asado | 31,85 / 1,25 / 35,95 | 456 | 0,443 | 64° |

El arroz solo queda en 0,93: tiene la dirección de "mucho carbohidrato", pero le falta proteína y grasa para
parecerse a un almuerzo completo.

### 1.4 La cantidad no cambia la similitud

**Media porción** de Sopa de Cangrejo es [10,4 ; 31,25 ; 8,4]: todos los números a la mitad.

- Producto punto = 2 323,6 (la mitad).
- Norma = 33,99 (la mitad).
- Similitud = 2 323,6 ÷ (33,99 × 68,48) = **0,998**, la misma.

Al multiplicar el vector por un número, el numerador y el denominador se multiplican por lo mismo y el número se
cancela. Por eso el motor puede ajustar la porción (½, 1, 1½, 2) en ACT-10 sin cambiar la similitud en ACT-11.

### 1.5 ¿Por qué coseno y no la distancia?

Otra forma de comparar vectores es la **distancia euclidiana** (qué tan lejos están las puntas de las flechas).
Pero la distancia mezcla **cantidad** y **composición**:

| Candidato | Distancia a la meta | Similitud coseno |
|---|---|---|
| Sopa de Cangrejo, 1 porción | 4,0 | 0,998 |
| Sopa de Cangrejo, ½ porción | 34,6 (parece "lejos") | 0,998 (igual) |
| Tocino de cerdo asado | **63,9** | 0,443 |
| Arroz blanco, 1 taza | 71,0 | **0,934** |

Con la distancia, **media porción** de la misma sopa parecería mucho peor, y el tocino quedaría **mejor que el
arroz** solo porque su porción está más cerca en tamaño. El coseno ignora el tamaño, del que ya se encargó el
filtro, y mira solo la proporción, que es lo que se quiere comparar. En la revisión, Puthran et al. (2025),
referencia [24] del artículo, también usan la similitud coseno para convertir el requerimiento en alimentos.

### 1.6 Lo que el coseno no ve

- **Solo mira los 3 macronutrientes.** No ve vitaminas, fibra, sodio ni azúcares. Lo que importa para la salud ya
  lo controla el filtro de ACT-10: sodio con hipertensión, azúcares e índice glucémico con diabetes, alérgenos
  siempre.
- **Compara en gramos.** Un gramo de grasa tiene 9 kcal y uno de proteína o carbohidrato 4 kcal, así que, para el
  coseno, la grasa "pesa" un poco menos que en energía. Se dejó en gramos porque así lo define el plan del
  proyecto ("vector [proteína, carbohidratos, grasa]").

## 2. Cómo se eligen las alternativas

1. **Puntaje** = similitud. Con diabetes, a un candidato **sin índice glucémico medido** (y con carbohidratos) se le
   restan 0,05: se permite, pero con menor prioridad, como dice la regla de ACT-05. Si casi no tiene
   carbohidratos (menos de 5 g por 100 g), el IG "no aplica" y no se le resta nada.
2. **Orden:** primero el mayor puntaje. Si dos empatan (a 4 decimales), va antes el que está más cerca de la meta
   de energía, y después el alimento antes que el plato.
3. **Elección.** Se considera "aceptable" un puntaje de 0,85 o más:
   1. se toman los mejores aceptables de **grupos distintos**, hasta 5;
   2. si son menos de 3, se completa con aceptables aunque **repitan grupo** (`grupoRepetido = true`);
   3. si aún son menos de 3, se completa con los demás candidatos (`pocoParecida = true`).

   En los casos 2 y 3 se agrega un **aviso**. Todos los candidatos ya cumplen las reglas de salud y alérgenos:
   lo único que cede es la variedad o el parecido, **nunca la salud**.

Todos los valores (3, 5, 0,85, 0,05, 5 g, 10 %) están en `parametros_motor.json`, en `comidas.ranking` y
`comidas.alternativas_por_comida`.

## 3. Grupos: los de la tabla, con correcciones

### 3.1 Grupos del motor

Para la variedad, el motor usa el grupo de la tabla de Ecuador, con estas correcciones. Están en
`catalogo.grupos_motor` y no cambian la base de datos (`GrupoCodigo` sigue igual):

| Alimentos | En la tabla | Grupo del motor | Por qué |
|---|---|---|---|
| 6 huevos (gallina, codorniz, pata) | Carnes y embutidos | **Huevos** (nuevo) | Si no, huevo y carne cuentan como lo mismo, y un bizcocho aparece como "Carnes" |
| 3 aceites (de achiote, canola en spray) | Bebidas | Grasas | Son aceites |
| Bebidas en polvo, chicha y café | Snacks | Bebidas | Son bebidas (la chicha y el café se recomiendan como merienda) |
| 7 salsas (ketchup, picante, de queso…) | Snacks | **Salsas y condimentos** (nuevo) | Son condimentos; no son aptas para ninguna comida, pero cuentan como ingrediente de los platos |

Las reglas del filtro (por ejemplo, los productos de marca con posibles alérgenos) siguen usando el grupo de la
tabla.

Se revisaron los 997 alimentos grupo por grupo. Lo demás sigue la convención de la tabla y se dejó así: choclo,
arveja y haba tiernas en Vegetales; aguacate y coco en Frutas; zanahoria blanca (arracacha) en Cereales, porque
es un tubérculo.

### 3.2 Alimentos que no son para adultos

NutriApp es para personas de 18 a 80 años, y estos dos productos estaban marcados como aptos para desayuno y
merienda. Ahora no se recomiendan (`catalogo.alimentos_excluidos`):

| Alimento | Qué es |
|---|---|
| "DHA, etapa 1, Nido, Nestlé Leche, materna, fluida, madura" | Leche **humana** (en inglés: *Milk, human*) |
| "Cereal para niños, de trigo y leche, Cerelac" | Cereal infantil |

### 3.3 Grupo de un plato

La categoría de las recetas no sirve como grupo: tiene 184 valores sin orden ("Verdura" y "Verduras"; "Res",
"Carne" y "Ternera"…). Por eso el grupo se calcula a partir de los ingredientes, usando los grupos del motor:

| Caso | Grupo del plato | Ejemplos |
|---|---|---|
| La proteína es el 10 % o más de su energía | El grupo que **más proteína** aporta | Seco de carne → Carnes. Encebollado → Pescados (tiene más yuca que pescado, pero la proteína es del pescado). Menestra de lentejas → Leguminosas. Huevos Benedict → Huevos |
| La proteína es menos del 10 % (postres, panes) | El grupo que **más energía** aporta, **sin contar la grasa de cocina ni las salsas** | Tarta de manzana → Frutas. Pan casero → Cereales. Morocho → Azúcares |
| Sin ingredientes con gramos (6 platos) | Otros | — |

La grasa de cocina no cuenta porque se usa para preparar, no es lo que se come. Por ejemplo, la receta de la
Menestra de lentejas trae 90 g de aceite (6 cucharadas de achiote en aceite) y, por energía, habría salido
"Grasas".

Resultado en los 471 platos: Carnes 126, Cereales 86, Lácteos 80, Azúcares 50, Pescados 49, Huevos 36,
Vegetales 18, Frutas 10, Grasas 8, Otros 6 y Leguminosas 2.

## 4. Combinaciones en el desayuno

**El problema:** el desayuno pedía 350 kcal o más, y casi ningún alimento llega solo a esa cantidad. Una fruta
tiene unas 55 kcal: ni el doble alcanza. Por eso solo pasaban panes y algunos platos, y el desayuno repetía grupo
en 8 de 20 perfiles.

**La solución:** en el desayuno se arman **combinaciones de 2 alimentos**, una base y un acompañamiento, como un
desayuno real. Ponte-Isminio et al. (2025), referencia [23] del artículo, también arman el desayuno como una
combinación de alimentos (por ejemplo, "Tostada, huevo y palta" en su figura 10). Se configura en
`comidas.combinaciones`:

| | Grupos | Cantidad |
|---|---|---|
| **Base** | Cereales, Huevos, Lácteos, Leguminosas | ½, 1, 1½ o 2 porciones |
| **Acompañamiento** | Frutas, Lácteos | 1 o 2 porciones |

Reglas de las combinaciones:

- **Cada parte** cumple por sí sola todas las reglas del filtro: comida, alérgenos, diabetes e hipertensión.
- Las dos partes son de **grupos distintos** y **no pueden ser las dos bebidas**. Una bebida es lo que va por
  100 ml o lo que se sirve en un vaso; la leche y la bebida de soya están "por 100 g".
- Se elige la cantidad de cada parte que deja la suma **más cerca de la meta**, y se acepta si queda en ±10 %
  (o ±15 %).
- El grupo de la combinación es **el de la base**. El ranking compara los nutrientes **sumados**.
- Si una de las dos partes no tiene IG medido, la combinación cuenta como "sin IG" para la penalización por
  diabetes.
- El Id de una combinación es `Id base × 10 000 + Id acompañamiento`. En la API viene con
  `tipo = "combinacion"` y una lista `componentes` con las dos partes.

Primero se probó con más grupos de base, y salieron combinaciones como "Chorizo crudo + Yogur" o "Bebida de
soya + Leche con chocolate". Por eso se quitó la carne de la base y se agregó la regla de "no dos bebidas".

**Antes y después:** con las combinaciones, solo 2 comidas de 80 repiten grupo, contra 8 sin ellas. Las 2 son
desayunos de perfiles que no comen lácteos **ni** huevo y además tienen otras restricciones, así que de verdad
tienen pocas opciones. Calcular los 20 perfiles completos (4 comidas cada uno) toma alrededor de 1 segundo en
total.

## 5. Endpoint

`GET /api/recomendaciones/alternativas?comida=desayuno` (con token). El parámetro `comida` es opcional, igual que
en candidatos.

| Respuesta | Cuándo |
|---|---|
| 200 | Alternativas de cada comida |
| 400 | `comida` desconocida |
| 401 | Sin token |
| 404 | La persona todavía no tiene perfil |
| 409 | Con los años, la edad salió del rango 18–80 |

Cada comida trae `metaKcal`, **`metaMacros`** (el vector de la meta), `totalCandidatos`, `suficiente`, `aviso` y
las alternativas. Cada alternativa trae:
- `posicion`, **`similitud`** y `puntaje`;
- `grupo`, `nombreGrupo`, `grupoRepetido` y `pocoParecida`;
- `tipo` ("alimento", "plato" o "combinacion");
- la cantidad ya ajustada, las kcal y los macronutrientes;
- las `reglas` que cumple (base de la ACT-12);
- en las combinaciones, `componentes`.

`GET /api/recomendaciones/candidatos` (ACT-10) también incluye ahora las combinaciones del desayuno, con el mismo
formato.

### Ejemplo: perfil del plan (F 30, ligera, bajar, sin lácteos)

| Comida | # | Alternativa | Grupo | Cantidad | kcal | P / C / G (g) | Similitud |
|---|---|---|---|---|---|---|---|
| **Desayuno** · meta 353 kcal · 17,6 / 44,1 / 11,8 | 1 | Bebida de soya **+** chonta hervida | Leguminosas | 1½ × 1 vaso + 1 porción | 357 | 18,8 / 46,5 / 10,7 | 0,999 |
| | 2 | Huevo de gallina **+** borojó | Huevos | 2 × 1 unidad + 2 × 1 porción | 356 | 17,4 / 47,2 / 10,9 | 0,999 |
| | 3 | Pan de trigo entero **+** aguacate | Cereales, tubérculos y plátanos | 2 × 1 unidad + 1/2 unidad | 348 | 12,9 / 44,6 / 13,1 | 0,995 |
| | 4 | Chonta roja hervida | Frutas | 2 × 1 porción | 370 | 4,8 / 70,2 / 7,8 | 0,945 |
| **Almuerzo** · meta 494 kcal · 24,7 / 61,7 / 16,5 | 1 | Sopa de Cangrejo | Pescados y mariscos | 1 porción (325 g) | 484 | 20,8 / 62,5 / 16,8 | 0,998 |
| | 2 | Chaulafán de Pollo | Carnes y embutidos | 1 porción (204 g) | 507 | 22 / 57,5 / 21 | 0,996 |
| | 3 | Espaguetis estilo chino | Cereales, tubérculos y plátanos | 1 porción (288 g) | 489 | 16,7 / 58,4 / 21 | 0,991 |
| | 4 | Menestra de Lentejas | Leguminosas | 1 porción (173 g) | 472 | 15,7 / 50,1 / 23,2 | 0,983 |
| | 5 | Ensalada de remolacha, huevo duro y cacahuetes | Huevos | 1½ porciones (447 g) | 519 | 18,2 / 34,3 / 34,3 | 0,883 |

El almuerzo tiene 86 candidatos, pero de solo 5 grupos: 58 de carnes, 13 de cereales, 12 de pescados, 2 de
huevos y 1 de leguminosas. Sin la regla de no repetir grupo, las 5 primeras serían casi todas de carne.

## 6. Resultados con 20 perfiles

Para cada comida: número de alternativas y rango de similitud, con el catálogo real. "repite" significa que se
tuvo que repetir grupo.

| Perfil | Desayuno | Almuerzo | Merienda | Cena |
|---|---|---|---|---|
| 01 Plan: F 30, ligera, bajar, sin lácteos | 4 · 0,94–1,00 | 5 · 0,88–1,00 | 5 · 0,94–1,00 | 5 · 0,88–1,00 |
| 02 M 23, moderada, mantener | 5 · 0,97–1,00 | 4 · 0,99–1,00 | 5 · 0,98–1,00 | 5 · 0,98–1,00 |
| 03 F 55, sedentaria, bajar, diabetes | 5 · 0,95–1,00 | 5 · 0,95–1,00 | 5 · 0,96–1,00 | 5 · 0,96–1,00 |
| 04 M 60, sedentario, mantener, hipertensión | 5 · 0,95–1,00 | 5 · 0,99–1,00 | 5 · 0,99–1,00 | 5 · 0,95–1,00 |
| 05 F 65, diabetes + hipertensión, sin gluten y lácteos | 4 · 0,92–1,00 | 3 · 0,97–0,99 | 3 · 0,94–1,00 | 5 · 0,88–0,99 |
| 06 M 25, muy activo, subir | 5 · 0,92–1,00 | 4 · 0,98–1,00 | 5 · 0,99–0,99 | 5 · 0,97–1,00 |
| 07 F 80, sedentaria, sin pescado ni mariscos | 5 · 0,95–1,00 | 4 · 0,88–1,00 | 5 · 0,97–1,00 | 5 · 0,96–1,00 |
| 08 F 18, activa, mantener, sin maní | 5 · 0,97–1,00 | 4 · 0,99–1,00 | 5 · 0,95–1,00 | 5 · 0,99–1,00 |
| 09 M 45, ligera, bajar, diabetes, sin huevo | 3 · 0,99–1,00 | 5 · 0,86–1,00 | 5 · 0,92–1,00 | 4 · 0,97–1,00 |
| 10 F 40, moderada, mantener, sin gluten | 5 · 0,99–1,00 | 5 · 0,98–1,00 | 5 · 0,95–0,99 | 5 · 0,96–1,00 |
| 11 M 35, activo, mantener, sin mariscos | 4 · 0,95–1,00 | 5 · 0,97–1,00 | 5 · 0,99–1,00 | 4 · 0,99–1,00 |
| 12 F 28, ligera, subir, sin frutos secos ni maní | 5 · 0,99–1,00 | 5 · 0,99–1,00 | 5 · 0,98–1,00 | 5 · 0,96–1,00 |
| 13 M 70, sedentario, bajar, diabetes + hipertensión | 4 · 0,99–1,00 | 5 · 0,95–1,00 | 5 · 0,96–1,00 | 5 · 0,98–1,00 |
| 14 F 50, ligera, mantener, hipertensión, sin soya | 5 · 0,97–1,00 | 4 · 0,99–1,00 | 5 · 0,98–1,00 | 5 · 0,98–1,00 |
| 15 M 19, moderada, subir, sin lácteos ni huevo | 3 (repite) · 0,98–0,99 | 3 · 0,96–0,99 | 5 · 0,94–1,00 | 3 · 0,96–1,00 |
| 16 F 35, sedentaria, bajar, sin gluten, lácteos y huevo | 3 · 0,94–1,00 | 3 · 0,94–1,00 | 5 · 0,91–1,00 | 5 · 0,88–0,99 |
| 17 M 52, moderada, bajar, hipertensión, sin pescado | 5 · 0,97–1,00 | 4 · 0,98–1,00 | 5 · 0,98–1,00 | 5 · 0,99–1,00 |
| 18 F 62, ligera, mantener, diabetes, sin ajonjolí | 5 · 0,99–1,00 | 5 · 0,88–1,00 | 5 · 0,92–1,00 | 5 · 0,97–1,00 |
| 19 M 30, muy activo, mantener, sin gluten | 5 · 0,92–1,00 | 3 · 0,97–1,00 | 5 · 0,97–0,99 | 4 · 0,99–1,00 |
| 20 F 45, moderada, bajar, diabetes, sin lácteos | 3 · 0,99–1,00 | 4 · 0,88–1,00 | 3 (repite) · 0,92–0,98 | 5 · 0,88–1,00 |

## 7. Archivos

| Archivo | Cambio |
|---|---|
| `RankingCoseno.cs` (nuevo) | Similitud coseno, puntaje y elección de las alternativas |
| `CatalogoMotor.cs` | Grupo del motor (`AlimentoMotor.Grupo`), exclusión de productos para bebés, grupo principal de los platos, nombres de grupos (incluye Huevos y Salsas), `EsBebida` |
| `FiltroReglas.cs` | Combinaciones del desayuno (`TipoCandidato.Combinacion`, `Componentes`). Cada candidato lleva su grupo del motor. `IgSinDato` es false cuando el IG "no aplica" |
| `ParametrosFiltro.cs`, `parametros_motor.json` | `comidas.ranking`, `comidas.combinaciones`, `catalogo.alimentos_excluidos` y `catalogo.grupos_motor` |
| `ProveedorCatalogoBd.cs`, `CatalogoCsv.cs` | Leen también `GruposAlimento` |
| `ContratosMotor.cs`, `RecomendacionesController.cs` | Nuevo `GET alternativas`; `tipo = "combinacion"` y `componentes`; la preparación (perfil, requerimiento, alérgenos y catálogo) se comparte con `candidatos` |

No cambia la base de datos: no hay migración ni hace falta volver a cargar el catálogo.

## 8. Pruebas

| Archivo | Pruebas | Qué cubre |
|---|---|---|
| `Motor/RankingCosenoTests.cs` | 13 | La fórmula (misma proporción = 1 aunque cambie el tamaño; vectores sin nada en común = 0; ejemplo a mano), orden, sin repetir grupo y máximo 5, repetir grupo con aviso, opción poco parecida solo si no hay otra forma, penalización por IG sin dato solo con diabetes, desempate por energía, nombres de grupos, grupo principal de un plato |
| `Motor/CombinacionesYGruposTests.cs` | 9 | Combinación cuando un alimento solo no llega, solo en el desayuno, cada parte cumple las reglas (alérgeno), no mismo grupo ni dos bebidas ni grupos que no son base, IG sin dato en una parte; reasignación de grupos (huevos, aceites, chicha, salsas) sin cambiar el de la tabla; leche materna y cereal infantil fuera; catálogo real |
| `Motor/RankingCatalogoRealTests.cs` | 28 | Los 20 perfiles con el catálogo real (3 a 5 alternativas, todas salen del filtro, orden por puntaje, grupos sin repetir salvo las marcadas, similitud ≥ 0,85 salvo las marcadas, la primera es la mejor de todos los candidatos), grupo de 7 platos conocidos, 13 grupos con nombre |
| `Motor/FiltroCatalogoRealTests.cs` (ACT-10) | — | Ahora revisa también cada parte de las combinaciones |
| `Api/RecomendacionesTests.cs` → `AlternativasTests` | 5 | 401, 404, perfil del plan (4 comidas, 3 a 5 alternativas, ordenadas, sin repetir grupo, meta de proteína del almuerzo 24,7 g), combinaciones del desayuno con sus 2 partes, 400 por comida desconocida |

Total esperado: **167 + 55 = 222 pruebas**.
