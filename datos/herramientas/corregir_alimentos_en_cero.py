"""
ACT-06.2 · Alimentos con energía, proteína, carbohidratos y grasa en 0.

La tabla USFQ trae 27 alimentos con los 4 valores en 0 (fuente: etiqueta del producto). La validación de energía
de ACT-04 (4P + 4C + 9G ± 15 %) no los detecta, porque 0 = 0. Unos son de verdad sin calorías; otros vienen de
etiquetas que declaran los valores POR SOBRE (1 g) redondeados a 0, o de bebidas con azúcar.

Este script aplica datos/correcciones/ACT-06.2_alimentos_en_cero.csv sobre datos/bd/Alimentos.csv. Es repetible:
aplicarlo dos veces deja el mismo resultado. Con --sql también escribe datos/bd/act06_2_corregir_ceros.sql para
actualizar una base ya cargada (Neon); eso queda para cuando las correcciones estén cerradas.

Decisiones:
  corregido        -> energía, macronutrientes y azúcares de la etiqueta por 100 g / 100 ml; IG "sin dato".
  verificado_cero  -> el 0 es correcto (producto sin calorías); se deja constancia en NotaLimpieza.
  sin_confirmar    -> no se encontró la etiqueta: se deja la energía en 0 (el motor no lo recomienda) pero los
                      azúcares pasan a "sin dato" y queda para revisión, así la regla de diabetes avisa en vez de
                      dar por hecho que no tiene azúcar.

Uso (desde la raíz del repositorio):
  python datos/herramientas/corregir_alimentos_en_cero.py         solo corrige Alimentos.csv
  python datos/herramientas/corregir_alimentos_en_cero.py --sql   además genera el SQL para Neon
"""
import csv
import io
import sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[2]
ALIMENTOS = RAIZ / "datos" / "bd" / "Alimentos.csv"
CORRECCIONES = RAIZ / "datos" / "correcciones" / "ACT-06.2_alimentos_en_cero.csv"
SQL = RAIZ / "datos" / "bd" / "act06_2_corregir_ceros.sql"
MARCA = "ACT-06.2:"


def num(x: str) -> str:
    """'90' -> '90.0' (mismo formato que el resto del CSV)."""
    return f"{float(x):.1f}" if x not in ("", None) else ""


def nota(actual: str, texto: str) -> str:
    base = actual.split(MARCA)[0].rstrip()          # repetible: quita la nota anterior de ACT-06.2
    return (base + " " if base else "") + f"{MARCA} {texto}"


def aplicar(fila: dict, c: dict) -> dict:
    f = dict(fila)
    fuente = f" Fuente: {c['Fuente']}" if c["Fuente"] else ""
    if c["Decision"] == "corregido":
        carb = float(c["CarbohidratosG"])
        fibra = float(f["FibraG"] or 0)
        f.update({
            "KcalPor100g": num(c["KcalPor100g"]), "ProteinaG": num(c["ProteinaG"]),
            "CarbohidratosG": num(c["CarbohidratosG"]), "GrasaG": num(c["GrasaG"]),
            "AzucaresG": num(c["AzucaresG"]), "CarbDisponibleG": f"{max(0.0, carb - fibra):.1f}",
            "IndiceGlucemico": "", "CategoriaIG": "sin dato", "CargaGlucemica100g": "",
            "CalidadAzucar": "alta", "CalidadIG": "sin dato", "Revisar": "false",
        })
        f["NotaLimpieza"] = nota(f["NotaLimpieza"], f"los 4 valores venían en 0; corregido con la etiqueta. {c['Motivo']}{fuente}")
    elif c["Decision"] == "verificado_cero":
        f["CalidadAzucar"] = "alta"
        f["NotaLimpieza"] = nota(f["NotaLimpieza"], f"0 kcal verificado. {c['Motivo']}{fuente}")
    elif c["Decision"] == "sin_confirmar":
        f.update({"AzucaresG": "", "CalidadAzucar": "sin dato", "Revisar": "true"})
        f["NotaLimpieza"] = nota(f["NotaLimpieza"], f"los 4 valores en 0 no son confiables; azúcares sin dato hasta confirmar la etiqueta. {c['Motivo']}")
    else:
        raise ValueError(f"Decisión desconocida en {c['Id']}: {c['Decision']}")
    return f


def linea(campos: list[str], valores: dict) -> str:
    s = io.StringIO()
    csv.writer(s, lineterminator="\n").writerow([valores[k] for k in campos])
    return s.getvalue()


def sql_valor(v: str, numerico: bool) -> str:
    if v == "":
        return "NULL"
    if numerico:
        return v
    if v in ("true", "false"):
        return v
    return "'" + v.replace("'", "''") + "'"


def main():
    correcciones = {c["Id"]: c for c in csv.DictReader(open(CORRECCIONES, encoding="utf-8"))}
    texto = ALIMENTOS.read_text(encoding="utf-8-sig")
    lineas = texto.splitlines(keepends=True)
    campos = next(csv.reader([lineas[0]]))
    if "CategoriaIG" not in campos:
        # ACT-07.3: Alimentos.csv ya está normalizado (sin columnas derivadas). Las correcciones ya están aplicadas y
        # el SQL para Neon quedó en datos/bd/migracion/1_act06_2_corregir_ceros.sql.
        print("Alimentos.csv ya está normalizado (ACT-07.3): no hay nada que aplicar. SQL: datos/bd/migracion/1_act06_2_corregir_ceros.sql")
        return 0

    salida, cambiadas = [lineas[0]], []
    for ln in lineas[1:]:
        fila = dict(zip(campos, next(csv.reader([ln]))))
        c = correcciones.get(fila["Id"])
        if c is None:
            salida.append(ln)
            continue
        nueva = aplicar(fila, c)
        salida.append(linea(campos, nueva))
        cambiadas.append(nueva)

    faltan = set(correcciones) - {f["Id"] for f in cambiadas}
    if faltan:
        raise SystemExit(f"Ids de la corrección que no están en Alimentos.csv: {sorted(faltan)}")
    ALIMENTOS.write_text("\ufeff" + "".join(salida), encoding="utf-8")   # con BOM, como el original

    from collections import Counter
    print(f"Alimentos.csv: {len(cambiadas)} filas actualizadas {dict(Counter(correcciones[f['Id']]['Decision'] for f in cambiadas))}")
    if "--sql" not in sys.argv[1:]:
        print("SQL para Neon: no se generó (usa --sql cuando las correcciones estén cerradas)")
        return

    # SQL para una base ya cargada (no borra nada: solo UPDATE de estas filas)
    columnas = ["KcalPor100g", "ProteinaG", "CarbohidratosG", "GrasaG", "AzucaresG", "CarbDisponibleG",
                "IndiceGlucemico", "CategoriaIG", "CargaGlucemica100g", "CalidadAzucar", "CalidadIG", "Revisar",
                "NotaLimpieza"]
    numericas = {"KcalPor100g", "ProteinaG", "CarbohidratosG", "GrasaG", "AzucaresG", "CarbDisponibleG",
                 "IndiceGlucemico", "CargaGlucemica100g"}
    sql = ["-- ACT-06.2 · Corrige los 27 alimentos que tenían energía y macronutrientes en 0.",
           "-- Generado por datos/herramientas/corregir_alimentos_en_cero.py. Solo hace UPDATE de esas filas:",
           "-- no borra perfiles, registros ni recomendaciones. Se puede ejecutar más de una vez.",
           "", "BEGIN;", ""]
    for f in cambiadas:
        sets = ", ".join(f'"{k}" = {sql_valor(f[k], k in numericas)}' for k in columnas)
        sql.append(f'UPDATE "Alimentos" SET {sets} WHERE "Id" = {f["Id"]};')
    sql += ["", "COMMIT;", "",
            "-- Verificación: deben salir 3 corregidos con energía > 0 y 0 alimentos sin justificar en 0",
            "SELECT 'corregidos' AS revision, COUNT(*) AS filas, 3 AS esperado FROM \"Alimentos\""
            " WHERE \"Id\" IN (736, 935, 936) AND \"KcalPor100g\" > 0",
            "UNION ALL SELECT 'en 0 sin nota ACT-06.2', COUNT(*), 0 FROM \"Alimentos\""
            " WHERE \"KcalPor100g\" = 0 AND \"NotaLimpieza\" NOT LIKE '%ACT-06.2:%';", ""]
    SQL.write_text("\n".join(sql), encoding="utf-8")
    print(f"SQL: {SQL.relative_to(RAIZ)}")


if __name__ == "__main__":
    main()
