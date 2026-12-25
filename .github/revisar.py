# Repasa lo que se rompe al trabajar varios en un proyecto de Unity, sin abrir Unity.
# Lo pasa GitHub en cada subida (.github/workflows/revision.yml) y se puede pasar a mano,
# desde la raiz del proyecto:  python .github/revisar.py
#
# Mira lo guardado en git, no la carpeta: para lo que aun no esta en un commit, "git add" antes.
import os, re, subprocess, sys

EN_GITHUB = os.environ.get("GITHUB_ACTIONS") == "true"
fallos = 0


def escapar(t):
    for a, b in (("%", "%25"), ("\r", ""), ("\n", " "), (":", "%3A"), (",", "%2C")):
        t = t.replace(a, b)
    return t


def fallo(titulo, casos, consejo, tope=15):
    """casos: lista de (archivo, detalle)."""
    global fallos
    casos = sorted(casos)
    if not casos:
        print("bien   " + titulo)
        return
    fallos += 1
    print("FALLO  " + titulo + " (" + str(len(casos)) + "). " + consejo)
    for archivo, detalle in casos[:tope]:
        print("         " + archivo + ("  " + detalle if detalle else ""))
        if EN_GITHUB:   # para que salga marcado en la pagina del commit o del pull request
            print("::error file=" + escapar(archivo) + ",title=" + escapar(titulo) + "::" + (detalle + ". " if detalle else "") + consejo)
    if len(casos) > tope:
        print("         ... y " + str(len(casos) - tope) + " mas")


def git(*args, entrada=None):
    return subprocess.run(["git", *args], input=entrada, stdout=subprocess.PIPE, check=True).stdout.decode("utf-8")


def contenidos(rutas):
    """(ruta, bytes) de cada archivo. Los de Git LFS salen como puntero, sin descargarlos."""
    p = subprocess.Popen(["git", "cat-file", "--batch"], stdin=subprocess.PIPE, stdout=subprocess.PIPE)
    for ruta in rutas:
        p.stdin.write((":" + ruta + "\n").encode("utf-8"))
        p.stdin.flush()
        cabecera = p.stdout.readline().split()
        if len(cabecera) < 3 or cabecera[1] != b"blob":
            continue
        datos = p.stdout.read(int(cabecera[2]))
        p.stdout.read(1)
        yield ruta, datos
    p.stdin.close()
    p.wait()


sys.stdout.reconfigure(encoding="utf-8")
os.chdir(git("rev-parse", "--show-toplevel").strip())
archivos = [a for a in git("ls-files", "-z").split("\0") if a]
hay = set(archivos)
for a in archivos:   # y sus carpetas
    while "/" in a:
        a = a.rsplit("/", 1)[0]
        hay.add(a)

# --- 1. Los .meta: sin ellos, a los demas se les rompen las referencias ---
# Unity no mira dentro de lo oculto (empieza por . o acaba en ~) ni de los plugins de Mac
oculto = re.compile(r"(^|/)(\.[^/]+|[^/]+~)(/|$)|\.(bundle|framework|app)/")
de_unity = [a for a in archivos if a.startswith("Assets/") and not oculto.search(a)]
fallo("Todo archivo de Assets con su .meta",
      [(a, "") for a in de_unity if not a.endswith(".meta") and a + ".meta" not in hay],
      "Sube tambien el .meta que crea Unity.")
sueltos = [a for a in de_unity if a.endswith(".meta") and a[:-5] not in hay]
fallo("Ningun .meta suelto",
      [(r, "") for r, d in contenidos(sueltos) if b"folderAsset: yes" not in d],   # git no guarda carpetas vacias
      "Falta subir su archivo, o sobra el .meta.")

# --- 2. Lo que hay escrito ---
TEXTO = (".cs", ".unity", ".prefab", ".asset", ".mat", ".meta", ".json", ".js", ".ts", ".md", ".py", ".txt", ".xaml", ".xml",
         ".yml", ".yaml", ".shader", ".hlsl", ".csproj", ".wwu", ".wproj", ".html", ".ps1", ".sh", ".controller", ".anim")
SECRETOS = [
    ("clave privada", rb"-----BEGIN [A-Z ]*PRIVATE KEY-----"),
    ("token de GitHub", rb"\b(gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{60,})"),
    ("clave de Google", rb"\bAIza[0-9A-Za-z_\-]{35}\b"),
    ("clave de AWS", rb"\bAKIA[0-9A-Z]{16}\b"),
    ("token de un servicio", rb"(?i)\b(vercel|discord|twitch|unity)[_-]?(token|secret|api[_-]?key)\b[\"']?\s*[:=]\s*[\"'][A-Za-z0-9_\-\.]{20,}[\"']"),
    ("cabecera de autorizacion", rb"(?i)authorization[\"']?\s*[:=]\s*[\"'](basic|bearer)\s+[A-Za-z0-9+/=_\-\.]{24,}"),
]
SECRETOS = [(que, re.compile(exp)) for que, exp in SECRETOS]
guids, repetidos, conflictos, secretos = {}, [], [], []
for ruta, datos in contenidos(a for a in archivos if a.lower().endswith(TEXTO)):
    if ruta.endswith(".meta"):
        m = re.search(rb"^guid: ([0-9a-f]{32})", datos, re.M)
        if m and guids.setdefault(m.group(1), ruta) != ruta:
            repetidos.append((ruta, "el mismo que " + guids[m.group(1)]))
        continue
    if re.search(rb"^(<<<<<<< |>>>>>>> )", datos, re.M):
        conflictos.append((ruta, ""))
    secretos += [(ruta, que) for que, exp in SECRETOS if exp.search(datos)]
fallo("Ningun identificador (guid) repetido", repetidos,
      "Se copio el archivo con su .meta: borra el .meta de la copia y deja que Unity cree otro.")
fallo("Ningun conflicto de git a medias", conflictos, "Quedan marcas <<<<<<< sin resolver.")
fallo("Ninguna clave en el repositorio, que es publico", secretos,
      "Anula esa clave ya. Borrarla del archivo no basta: se queda en el historial.")

# --- 3. Git LFS ---
filtros = git("check-attr", "--stdin", "-z", "filter", entrada="\0".join(archivos).encode("utf-8")).split("\0")
en_lfs = [filtros[i] for i in range(0, len(filtros) - 2, 3) if filtros[i + 2] == "lfs"]
objeto = {l.split("\t", 1)[1]: l.split()[1] for l in git("ls-files", "-s", "-z").split("\0") if l}
medidas = git("cat-file", "--batch-check=%(objectsize)", entrada="\n".join(objeto.values()).encode()).split("\n")
medida = {a: int(m) if m.isdigit() else 0 for a, m in zip(objeto, medidas)}
fallo("Audio, modelos e imagenes por Git LFS", [(a, "") for a in en_lfs if medida[a] > 1024],   # un puntero mide unos 130 bytes
      "Instala Git LFS (git lfs install) y vuelve a anadir el archivo.")
MB = 1024 * 1024
fallo("Ningun archivo cerca de los 100 MB", [(a, str(n // MB) + " MB") for a, n in medida.items() if n > 90 * MB],
      "GitHub los rechaza: tienen que ir por Git LFS.")

# --- 4. Lo que se crea en partida tiene que estar en la lista de red, y encendido ---
LISTA = "Assets/DefaultNetworkPrefabs.asset"
NETWORK_OBJECT = b"guid: d5a57f767e5e46a458fc5d3c628d0cbb"
guid_de = {ruta[:-5]: g for g, ruta in guids.items()}
apuntados = {g for _, d in contenidos([LISTA]) for g in re.findall(rb"Prefab: \{fileID: -?\d+, guid: ([0-9a-f]{32})", d)}
faltan, apagados = [], []
for ruta, datos in contenidos(a for a in archivos if a.startswith("Assets/_Posuying/") and a.endswith(".prefab")):
    if NETWORK_OBJECT not in datos:
        continue
    if guid_de.get(ruta) not in apuntados:
        faltan.append((ruta, ""))
    trozos = re.split(rb"^--- ", datos, flags=re.M)
    raiz = next((t for t in trozos if re.match(rb"!u!(4|224) ", t) and b"\n  m_Father: {fileID: 0}" in t), b"")
    dueno = re.search(rb"m_GameObject: \{fileID: (-?\d+)\}", raiz)
    if dueno and any(t.startswith(b"!u!1 &" + dueno.group(1)) and b"\n  m_IsActive: 0" in t for t in trozos):
        apagados.append((ruta, ""))
fallo("Todo prefab de red en DefaultNetworkPrefabs", faltan,
      "Anadelo a " + LISTA + ": si no, a los demas jugadores no les aparece.")
fallo("Los prefabs de red, con la raiz encendida", apagados,
      "Activa el objeto de arriba del prefab: apagado, es invisible para los invitados.")

# --- 5. Los ajustes graficos estan repetidos en el juego y en el launcher ---
JUEGO, LAUNCHER = "Assets/_Posuying/Scripts/Ajustes/GameSettings.cs", "Launcher/Nucleo/Graficos.cs"
claves = {ruta: set(re.findall(rb'"(opt_\w+)"', d)) for ruta, d in contenidos([JUEGO, LAUNCHER])}
fallo("El launcher y el juego guardan los graficos con el mismo nombre",
      [(LAUNCHER, k.decode()) for k in claves.get(LAUNCHER, set()) - claves.get(JUEGO, set())],
      "Cambialo a la vez en " + JUEGO + " y en " + LAUNCHER + ".")

# --- 6. Documentacion ---
rotos = []
for ruta, datos in contenidos(a for a in archivos if a.endswith(".md") and (a.startswith("Docs/") or "/" not in a)):
    texto = re.sub(r"```.*?```|`[^`]*`", "", datos.decode("utf-8", "replace"), flags=re.S)
    for destino in re.findall(r"\]\(([^)\s]+)\)", texto):
        if re.match(r"[a-z]+:|#", destino):
            continue
        real = os.path.normpath(os.path.join(os.path.dirname(ruta), destino.split("#")[0].replace("%20", " "))).replace("\\", "/")
        if real not in hay:
            rotos.append((ruta, "-> " + destino))
fallo("Ningun enlace roto en la documentacion", rotos, "Corrige la ruta o sube el archivo que falta.")

print("\n" + (str(fallos) + " cosas por arreglar." if fallos else "Todo bien."))
sys.exit(1 if fallos else 0)
