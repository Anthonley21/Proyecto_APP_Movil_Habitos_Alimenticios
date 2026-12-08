"""ACT-07.3 · Normalización de la base: transforma los CSV de datos/bd y genera el SQL de datos para una base ya cargada.

Se ejecutó UNA vez sobre los CSV de ACT-06/06.2; queda en el repositorio para documentar cómo se hizo cada cambio.
Si se vuelve a ejecutar sobre los CSV ya normalizados, se detiene sin tocar nada.

Uso (desde la raíz del repositorio):
    python datos/herramientas/normalizar_catalogo.py

Qué hace:
1. Tablas en plural: AlimentoAlergeno.csv → AlimentosAlergenos.csv, AlimentoTipoComida.csv → AlimentosTiposComida.csv,
   PlatoTipoComida.csv → PlatosTiposComida.csv.
2. Alimentos (3FN y catálogo):
   - quita CarbDisponibleG, CategoriaIG y CargaGlucemica100g (se calculan de carbohidratos, fibra e IG);
   - Fuente (texto repetido en 997 filas) → FuenteId + FuentesDatos.csv.
3. Platos (1FN y 3FN):
   - Categoria "Tipo - Subtipo" → CategoriasPlato.csv + PlatosCategorias.csv (un plato puede tener varios tipos,
     p. ej. "Desayuno/Plato Principal") y la columna Subtipo;
   - PaisOrigen "Italia/Ecuador (adaptación)" → Origenes.csv + PlatosOrigenes.csv y la columna NotaOrigen;
   - quita EsEcuatoriana (se deduce: el plato tiene "Ecuador" entre sus orígenes);
   - quita IngredientesSinEquivalente (ya está en PlatoIngredientes: los que no tienen alimento equivalente);
   - Tiempo "02:30" → TiempoMin = 150.
4. Escribe datos/bd/migracion/3_normalizacion_datos.sql: para la base de Neon que ya tiene datos de usuarios.
   Se ejecuta DESPUÉS de `dotnet ef database update` (migración Normalizacion): llena las tablas nuevas y las
   columnas nuevas con UPDATE por Id. No borra nada.
"""
import csv
import re
import sys
from pathlib import Path

BD = Path("datos/bd")
SALIDA_SQL = BD / "migracion" / "3_normalizacion_datos.sql"

RENOMBRAR = {
    "AlimentoAlergeno.csv": "AlimentosAlergenos.csv",
    "AlimentoTipoComida.csv": "AlimentosTiposComida.csv",
    "PlatoTipoComida.csv": "PlatosTiposComida.csv",
}

# Mismos orígenes con distinto nombre → uno solo
ORIGEN_UNIFICAR = {
    "Oriente Medio": "Medio Oriente",
    "Países de la ex-URSS": "Ex-Unión Soviética",
    "Asiático": "Asia",
    "Norte": "Europa del Norte",   # "Europa del Este/Norte"
}
DESCONOCIDO = "Desconocido"

CATEGORIA_UNIFICAR = {"Preparación Básica": "Preparación Base"}


def leer(nombre):
    with open(BD / nombre, encoding="utf-8-sig", newline="") as f:
        r = csv.DictReader(f)
        return r.fieldnames, list(r)


def escribir(nombre, columnas, filas):
    with open(BD / nombre, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=columnas, lineterminator="\n")
        w.writeheader()
        for fila in filas:
            w.writerow({c: fila.get(c, "") for c in columnas})


def partir_origen(texto):
    """'Italia/Ecuador (adaptación)' → (['Italia', 'Ecuador'], 'adaptación'); 'Desconocido (x)' → ([], 'x')."""
    texto = texto.strip()
    if texto == "Francia (clásico con sidra de Normandía) / Europa Central":   # único caso con la nota en medio
        return ["Francia", "Europa Central"], "clásico con sidra de Normandía"
    m = re.match(r"^(.*?)\s*(?:\((.*)\))?$", texto)
    principal, nota = m.group(1).strip(), (m.group(2) or "").strip() or None
    origenes = [] if principal == DESCONOCIDO else [ORIGEN_UNIFICAR.get(p.strip(), p.strip()) for p in principal.split("/")]
    return origenes, nota


def partir_categoria(texto):
    """'Desayuno/Plato Principal - Huevos' → (['Desayuno', 'Plato Principal'], 'Huevos'); 'Pan' → (['Pan'], None)."""
    tipo, _, subtipo = texto.partition(" - ")
    tipos = [CATEGORIA_UNIFICAR.get(t.strip(), t.strip()) for t in tipo.split("/")]
    return tipos, subtipo.strip() or None


def minutos(hhmm):
    m = re.fullmatch(r"(\d{1,2}):(\d{2})", hhmm.strip())
    if not m:
        raise ValueError(f"Tiempo no válido: {hhmm!r}")
    return int(m.group(1)) * 60 + int(m.group(2))


def sql_texto(v):
    return "NULL" if v in (None, "") else "'" + str(v).replace("'", "''") + "'"


def main():
    _, alimentos = leer("Alimentos.csv")
    if "Fuente" not in alimentos[0]:
        print("Los CSV ya están normalizados: no se hizo nada.")
        return 0

    # 1. Renombrar CSV de tablas intermedias
    for viejo, nuevo in RENOMBRAR.items():
        (BD / viejo).rename(BD / nuevo)

    # 2. Alimentos
    col_al, alimentos = leer("Alimentos.csv")
    fuentes = []
    for a in alimentos:
        if a["Fuente"] not in fuentes:
            fuentes.append(a["Fuente"])
    id_fuente = {n: i + 1 for i, n in enumerate(fuentes)}
    for a in alimentos:
        a["FuenteId"] = id_fuente[a["Fuente"]]
    quitar = {"CarbDisponibleG", "CategoriaIG", "CargaGlucemica100g", "Fuente"}
    col_al_nuevas = [c if c != "Fuente" else "FuenteId" for c in col_al if c not in quitar - {"Fuente"}]
    escribir("Alimentos.csv", col_al_nuevas, alimentos)
    escribir("FuentesDatos.csv", ["Id", "Nombre"], [{"Id": i, "Nombre": n} for n, i in id_fuente.items()])

    # 3. Platos
    col_pl, platos = leer("Platos.csv")
    categorias, origenes = [], []
    pl_cat, pl_ori = [], []
    for p in platos:
        tipos, p["Subtipo"] = partir_categoria(p["Categoria"])
        for orden, t in enumerate(tipos, 1):
            if t not in categorias:
                categorias.append(t)
            pl_cat.append({"PlatoId": p["Id"], "CategoriaId": categorias.index(t) + 1, "Orden": orden})
        oris, p["NotaOrigen"] = partir_origen(p["PaisOrigen"])
        for orden, o in enumerate(oris, 1):
            if o not in origenes:
                origenes.append(o)
            pl_ori.append({"PlatoId": p["Id"], "OrigenId": origenes.index(o) + 1, "Orden": orden})
        # EsEcuatoriana se deduce de los orígenes: comprobar que no se pierde nada
        if (p["EsEcuatoriana"] == "true") != ("Ecuador" in oris):
            raise SystemExit(f"Plato {p['Id']}: EsEcuatoriana={p['EsEcuatoriana']} no coincide con {oris}")
        p["TiempoMin"] = minutos(p["Tiempo"])
    quitar = {"Categoria", "PaisOrigen", "EsEcuatoriana", "IngredientesSinEquivalente", "Tiempo"}
    col_pl_nuevas = []
    for c in col_pl:
        if c == "Categoria":
            col_pl_nuevas.append("Subtipo")
        elif c == "PaisOrigen":
            col_pl_nuevas.append("NotaOrigen")
        elif c == "Tiempo":
            col_pl_nuevas.append("TiempoMin")
        elif c not in quitar:
            col_pl_nuevas.append(c)
    escribir("Platos.csv", col_pl_nuevas, platos)
    escribir("CategoriasPlato.csv", ["Id", "Nombre"], [{"Id": i + 1, "Nombre": n} for i, n in enumerate(categorias)])
    escribir("PlatosCategorias.csv", ["PlatoId", "CategoriaId", "Orden"], pl_cat)
    escribir("Origenes.csv", ["Id", "Nombre"], [{"Id": i + 1, "Nombre": n} for i, n in enumerate(origenes)])
    escribir("PlatosOrigenes.csv", ["PlatoId", "OrigenId", "Orden"], pl_ori)

    # 4. SQL de datos para una base ya cargada (Neon)
    s = [
        "-- ACT-07.3 · Datos de la normalización para una base que YA tiene el catálogo y datos de usuarios.",
        "-- Generado por datos/herramientas/normalizar_catalogo.py. Ejecutar DESPUÉS de `dotnet ef database update`",
        "-- (migración Normalizacion), en la base nutriapp. No borra nada: llena las tablas nuevas y las columnas",
        "-- nuevas. Se puede ejecutar más de una vez (ON CONFLICT DO NOTHING / UPDATE con los mismos valores).",
        "",
        "BEGIN;",
        "",
        "-- Catálogos nuevos",
    ]
    for n, i in id_fuente.items():
        s.append(f'INSERT INTO "FuentesDatos" ("Id", "Nombre") VALUES ({i}, {sql_texto(n)}) ON CONFLICT DO NOTHING;')
    for i, n in enumerate(categorias, 1):
        s.append(f'INSERT INTO "CategoriasPlato" ("Id", "Nombre") VALUES ({i}, {sql_texto(n)}) ON CONFLICT DO NOTHING;')
    for i, n in enumerate(origenes, 1):
        s.append(f'INSERT INTO "Origenes" ("Id", "Nombre") VALUES ({i}, {sql_texto(n)}) ON CONFLICT DO NOTHING;')
    s += ["", "-- Platos: tipos y orígenes (1FN)"]
    s.append('INSERT INTO "PlatosCategorias" ("PlatoId", "CategoriaId", "Orden") VALUES')
    s.append(",\n".join(f"({x['PlatoId']}, {x['CategoriaId']}, {x['Orden']})" for x in pl_cat) + "\nON CONFLICT DO NOTHING;")
    s.append('INSERT INTO "PlatosOrigenes" ("PlatoId", "OrigenId", "Orden") VALUES')
    s.append(",\n".join(f"({x['PlatoId']}, {x['OrigenId']}, {x['Orden']})" for x in pl_ori) + "\nON CONFLICT DO NOTHING;")
    s += ["", "-- Columnas nuevas de Alimentos y Platos (por Id)"]
    s.append('UPDATE "Alimentos" a SET "FuenteId" = v.f FROM (VALUES')
    s.append(",\n".join(f"({a['Id']}, {a['FuenteId']})" for a in alimentos) + ') AS v(id, f) WHERE a."Id" = v.id;')
    s.append('UPDATE "Platos" p SET "Subtipo" = v.s, "NotaOrigen" = v.n, "TiempoMin" = v.t FROM (VALUES')
    s.append(",\n".join(
        f"({p['Id']}, {sql_texto(p['Subtipo'])}::varchar, {sql_texto(p['NotaOrigen'])}::varchar, {p['TiempoMin']})"
        for p in platos) + ') AS v(id, s, n, t) WHERE p."Id" = v.id;')
    s += ["", "COMMIT;", "", "-- Verificación: todo debe decir OK",
          "SELECT tabla, filas, esperado, CASE WHEN filas = esperado THEN 'OK' ELSE 'DIFERENTE' END AS estado FROM ("]
    checks = [
        ("FuentesDatos", 'SELECT COUNT(*) FROM "FuentesDatos"', len(id_fuente)),
        ("CategoriasPlato", 'SELECT COUNT(*) FROM "CategoriasPlato"', len(categorias)),
        ("Origenes", 'SELECT COUNT(*) FROM "Origenes"', len(origenes)),
        ("PlatosCategorias", 'SELECT COUNT(*) FROM "PlatosCategorias"', len(pl_cat)),
        ("PlatosOrigenes", 'SELECT COUNT(*) FROM "PlatosOrigenes"', len(pl_ori)),
        ("Alimentos sin FuenteId", 'SELECT COUNT(*) FROM "Alimentos" WHERE "FuenteId" IS NULL', 0),
        ("Platos sin TiempoMin", 'SELECT COUNT(*) FROM "Platos" WHERE "TiempoMin" IS NULL', 0),
        ("Platos sin categoría", 'SELECT COUNT(*) FROM "Platos" p WHERE NOT EXISTS (SELECT 1 FROM "PlatosCategorias" c WHERE c."PlatoId" = p."Id")', 0),
        ("Platos ecuatorianos", 'SELECT COUNT(DISTINCT po."PlatoId") FROM "PlatosOrigenes" po JOIN "Origenes" o ON o."Id" = po."OrigenId" WHERE o."Nombre" = \'Ecuador\'',
         sum(1 for p in platos if p["EsEcuatoriana"] == "true")),
    ]
    s.append("\n  UNION ALL ".join(f"SELECT '{t}' AS tabla, ({q}) AS filas, {e} AS esperado" for t, q, e in checks))
    s.append(") c;")
    SALIDA_SQL.parent.mkdir(parents=True, exist_ok=True)
    SALIDA_SQL.write_text("\n".join(s) + "\n", encoding="utf-8")

    print(f"Fuentes: {len(id_fuente)} · categorías: {len(categorias)} · orígenes: {len(origenes)}")
    print(f"PlatosCategorias: {len(pl_cat)} · PlatosOrigenes: {len(pl_ori)}")
    print(f"SQL: {SALIDA_SQL}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
