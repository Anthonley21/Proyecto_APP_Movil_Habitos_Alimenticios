# ACT-06.2 · Alimentos con los 4 valores en 0

**Corrección del catálogo (Sprint 2, después de la revisión).** La tabla de la USFQ trae **27 alimentos** con
energía, proteína, carbohidratos y grasa en 0. Los 27 vienen de la fuente "7 = etiqueta del producto".

La limpieza de la ACT-04 no los detectó: su validación es `4P + 4C + 9G ≈ energía (±15 %)`, y con todo en 0 da
0 = 0. Por eso la ACT-06 tampoco los revisó. Además, la ACT-06 estimó sus azúcares en 0 a partir de esos
carbohidratos en 0, así que el error pasó también a la regla de diabetes.

## Qué se encontró

| Grupo | Cuántos | Ejemplos | Decisión |
|---|---|---|---|
| **De verdad sin calorías** | 16 | Coca-Cola Zero y Light, Sprite sin calorías, Tesalia Ice, tés sin azúcar, Fuze Tea limón, G Active, Clight, stevia y sucralosa en gotas | `verificado_cero`: se queda en 0, con la nota |
| **Con azúcar, registrados en 0** | 3 | Splenda Original, Powerade, Inca Kola original | `corregido`: valores de la etiqueta |
| **Sin etiqueta para confirmar** | 8 | Stevia y sucralosa en polvo, fruta del monje, bebida en polvo Supermaxi, Tropical, Quintuple piña | `sin_confirmar`: azúcares "sin dato" y `Revisar = true` |

**Por qué Splenda no es 0.** La etiqueta da los valores **por sobre de 1 g** y los redondea a 0. Pero Splenda
es casi toda dextrosa y maltodextrina, que se ponen para darle volumen. Por 100 g tiene 360 kcal y 90 g de
azúcares.

**Por qué no se "corrigió" todo con datos de otros países.** Varias bebidas de Ecuador se reformularon con
edulcorantes. Por ejemplo, Fuze Tea limón y G Active tienen 0 kcal, mientras que en otros países llevan azúcar.
Por eso solo se corrigió lo que tiene una etiqueta clara.

- **Powerade:** en Ecuador hay sabores con azúcar (Citrus Maracuyá: 60 kcal por 240 ml) y sin calorías (Uva).
  Como el nombre no dice el sabor, se usó la versión con azúcar. Es lo seguro para la regla de diabetes.
- **Los 8 sin confirmar:** se dejan en 0 kcal, así que el motor no los recomienda (la regla `calidad_dato` de la
  ACT-10 ya descarta lo que tiene 0 kcal). Sus azúcares pasan a **"sin dato"**. Con eso, una persona con
  diabetes que los busque o registre ve "No hay dato de sus azúcares", en vez de un 0 que no es cierto.

## Valores corregidos (por 100 g o 100 ml)

| Id | Alimento | kcal | Carbohidratos | Azúcares | Fuente |
|---|---|---|---|---|---|
| 736 | Splenda Original | 360 | 90 g | 90 g | Etiqueta del producto (dextrosa, maltodextrina, sucralosa) |
| 935 | Powerade | 25 | 5,8 g | 5,8 g | Coca-Cola Ecuador, Powerade Citrus Maracuyá |
| 936 | Inca Kola original | 42 | 10,5 g | 10,5 g | Coca-Cola Perú, Inca Kola (84 kcal por 200 ml) |

Proteína y grasa quedan en 0. El índice glucémico de estos 3 pasa a "sin dato": antes decía "no aplica", porque
los carbohidratos eran 0.

Cada fila guarda en `NotaLimpieza` qué se hizo y de dónde salió el dato, por ejemplo
"ACT-06.2: los 4 valores venían en 0; corregido con la etiqueta… Fuente: …". El detalle de los 27, con los
enlaces, está en `datos/correcciones/ACT-06.2_alimentos_en_cero.csv`.

## Efecto en la app

- **Menús:** no cambian. Se probaron los 20 perfiles de prueba y tu perfil de 2589 kcal, y salen las mismas
  alternativas que antes.
- **Registro y progreso (ACT-12):** una Inca Kola ahora suma 42 kcal por 100 ml, no 0.
- **Diabetes:** la Inca Kola avisa "Tiene muchos azúcares" (10,5 g ≥ 7,5 g por 100 ml). Los 8 sin confirmar
  avisan "No hay dato de sus azúcares".
- **Candidatos:** Powerade e Inca Kola ya tienen energía, así que pueden aparecer como **candidatos** de merienda
  (ACT-10) si caen en el rango de energía. No entran en las alternativas: su mezcla de nutrientes (solo
  carbohidratos) pierde frente a otras opciones.

## Regla nueva

`AlimentosEnCeroTests` falla si algún alimento queda con los 4 valores en 0 **sin** haber sido revisado en la
ACT-06.2, es decir, sin la nota. Así no vuelve a pasar sin que nadie lo note.

## Archivos

| Archivo | Qué es |
|---|---|
| `datos/correcciones/ACT-06.2_alimentos_en_cero.csv` | **Nuevo.** Los 27: decisión, valores, fuente y motivo |
| `datos/herramientas/corregir_alimentos_en_cero.py` | **Nuevo.** Aplica las correcciones a `Alimentos.csv` (repetible); con `--sql` genera el SQL para Neon |
| `datos/bd/Alimentos.csv` | **Modificado.** Las 27 filas |
| `tests/NutriApp.Tests/Motor/AlimentosEnCeroTests.cs` | **Nuevo.** 7 pruebas |
| `docs/ACT-06.2_AlimentosEnCero.md` | Este documento |

## Cómo aplicarlo

1. Copia los archivos y ejecuta `dotnet build` y `dotnet test`: debe dar **381** pruebas (374 + 7). Las pruebas
   leen `datos/bd/Alimentos.csv`, así que ya usan los valores corregidos.
2. **Neon todavía no se actualiza.** Puede haber más correcciones del catálogo después de la revisión, así que
   el cambio en la base se hará una sola vez, al final. Mientras tanto, la API conectada a Neon sigue mostrando
   los valores viejos (Inca Kola en 0); el CSV y las pruebas ya tienen los nuevos.

**Pendiente para cuando las correcciones estén cerradas:**

1. Ejecutar `python datos/herramientas/corregir_alimentos_en_cero.py --sql`, que genera
   `datos/bd/act06_2_corregir_ceros.sql`: solo `UPDATE` de estas filas, sin borrar perfiles ni registros.
2. Ejecutar ese SQL en Neon, en la base `nutriapp`.
3. Reiniciar la API: el catálogo se carga en memoria al arrancar.

Si cambian las correcciones (por ejemplo, al confirmar la etiqueta de un "sin confirmar"), edita el CSV de
`datos/correcciones/` y vuelve a ejecutar el script.
