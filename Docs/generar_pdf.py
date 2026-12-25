# Junta la bitacora y las guias en un solo PDF con portada, indice y paginas numeradas.
#
# Uso, desde la raiz del proyecto:  python Docs/generar_pdf.py
# No hay que instalar nada: usa Python y Edge o Chrome para imprimir.
#
# Para anadir un documento al PDF, ponlo en CAPITULOS.
import datetime, html, os, re, shutil, subprocess, sys, tempfile, unicodedata
from pathlib import Path

DOCS = Path(__file__).resolve().parent
SALIDA = DOCS / "Posuying-Bitacora.pdf"

CAPITULOS = [
    ("Bitácora", ["bitacora.md"]),
    ("Guía del proyecto", ["01-codigo.md", "02-unity.md", "03-wwise.md", "04-red-y-nube.md",
                           "05-builds-y-pruebas.md", "06-recetas.md", "07-trampas.md", "08-estado.md", "09-launcher.md"]),
    ("Anexo", ["catalogo-scripts.md"]),
]
MESES = "enero febrero marzo abril mayo junio julio agosto septiembre octubre noviembre diciembre".split()

CSS = """
@page { size: A4; margin: 20mm 18mm 18mm; @bottom-right { content: counter(page); font: 9pt Arial; color: #777; }
        @bottom-left { content: "Posuying · Bitácora del proyecto"; font: 9pt Arial; color: #777; } }
@page portada { margin: 0; @bottom-right { content: none } @bottom-left { content: none } }
* { box-sizing: border-box; }
body { margin: 0; font: 10.5pt/1.5 "Segoe UI", Arial, sans-serif; color: #24282d; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
.portada { page: portada; height: 297mm; background: #0E1114; color: #E9E6DF; padding: 32mm 22mm; display: flex; flex-direction: column; justify-content: space-between; break-after: page; }
.portada .ceja { color: #E8695C; letter-spacing: 3px; text-transform: uppercase; font-size: 11pt; }
.portada h1 { color: #E9E6DF; font: 700 54pt/1.02 Oswald, "Arial Narrow", Arial; text-transform: uppercase; margin: 0 0 8mm; border: 0; }
.portada h1 span { color: #E8695C; }
.portada p { margin: 0; color: #A9A49A; font-size: 13pt; }
h1, h2, h3 { font-family: Oswald, "Arial Narrow", Arial; line-height: 1.15; color: #14171b; break-after: avoid; }
h1 { font-size: 27pt; margin: 0 0 6mm; padding-bottom: 3mm; border-bottom: 2pt solid #E8695C; }
h2 { font-size: 16pt; margin: 8mm 0 2.5mm; }
h3 { font-size: 12.5pt; margin: 6mm 0 2mm; }
.doc { break-before: page; }
p { margin: 0 0 2.8mm; } ul, ol { margin: 0 0 3mm; padding-left: 6mm; } li { margin: 0 0 1mm; }
a { color: #b23c30; text-decoration: none; }
code { font: 9pt Consolas, monospace; background: #f1efeb; padding: 0 1mm; border-radius: 2px; overflow-wrap: anywhere; }
pre { background: #f1efeb; padding: 3mm 4mm; white-space: pre-wrap; break-inside: avoid; margin: 0 0 4mm; } pre code { background: none; padding: 0; }
table { border-collapse: collapse; width: 100%; margin: 0 0 4.5mm; font-size: 9.5pt; }
th { text-align: left; color: #b23c30; border-bottom: 1.2pt solid #24282d; padding: 1.4mm 2mm; } td { border-bottom: .5pt solid #d5d1ca; padding: 1.4mm 2mm; vertical-align: top; }
tr { break-inside: avoid; } thead { display: table-header-group; }
img { max-width: 100%; max-height: 95mm; display: block; margin: 1mm 0 3mm; break-inside: avoid; }
.indice .parte { font: 700 12pt Oswald, "Arial Narrow", Arial; color: #b23c30; text-transform: uppercase; margin: 6mm 0 1.5mm; break-after: avoid; }
.indice a { display: flex; color: #24282d; padding: .7mm 0; } .indice a.n1 { font-weight: 600; margin-top: 1.5mm; } .indice a.n2 { padding-left: 6mm; font-size: 9.5pt; color: #555; }
.indice a i { flex: 1; border-bottom: .8pt dotted #bbb; margin: 0 2mm 1.3mm; }
"""

def ancla(texto):
    # Sin acentos: el PDF guarda mal los nombres que los llevan
    t = unicodedata.normalize("NFD", re.sub(r"[`*]", "", texto.lower())).encode("ascii", "ignore").decode()
    return re.sub(r"\s", "-", re.sub(r"[^\w\s-]", "", t).strip())

def destino(url, base, conocidos):
    """Enlaces entre documentos -> dentro del PDF. Los que van a archivos del proyecto se quedan en texto."""
    if url.startswith("http"): return url
    ruta, _, parte = url.partition("#")
    nombre = Path(ruta).stem if ruta else base
    clave = nombre + ("-" + ancla(parte) if parte else "")
    return "#" + clave if clave in conocidos else ("#" + nombre if nombre in conocidos else None)

def linea(t, base, conocidos):
    trozos = []
    def guardar(h):
        trozos.append(h); return "\0%d\0" % (len(trozos) - 1)
    t = re.sub(r"`([^`]+)`", lambda m: guardar("<code>%s</code>" % html.escape(m[1])), t)
    t = html.escape(t.replace("\\|", "|"), quote=False)
    def imagen(m):
        f = DOCS / m[2]
        if not f.exists(): sys.exit("Falta la imagen %s (en %s.md)" % (m[2], base))
        return guardar('<img src="%s" alt="%s">' % (f.as_uri(), html.escape(m[1])))
    t = re.sub(r"!\[([^\]]*)\]\(([^)]+)\)", imagen, t)
    def enlace(m):
        d = destino(html.unescape(m[2]), base, conocidos)
        return '<a href="%s">%s</a>' % (html.escape(d), m[1]) if d else m[1]
    t = re.sub(r"\[([^\]]+)\]\(([^)]+)\)", enlace, t)
    t = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", t)
    while "\0" in t: t = re.sub("\0(\\d+)\0", lambda m: trozos[int(m[1])], t)
    return t

def convertir(texto, base, conocidos, titulos):
    """El Markdown que usamos aqui: titulos, parrafos, listas, tablas, codigo e imagenes."""
    L, s, i = texto.splitlines(), [], 0
    f = lambda t: linea(t, base, conocidos)
    while i < len(L):
        l = L[i]
        if l.startswith("```"):
            j = i + 1
            while j < len(L) and not L[j].startswith("```"): j += 1
            s.append("<pre><code>%s</code></pre>" % html.escape("\n".join(L[i + 1:j]))); i = j + 1; continue
        m = re.match(r"(#{1,3}) (.+)", l)
        if m:
            n = len(m[1]); ident = base if n == 1 else base + "-" + ancla(m[2])
            titulos.append((n, ident, re.sub(r"[`*]", "", m[2])))
            s.append('<h%d id="%s">%s</h%d>' % (n, ident, f(m[2]), n)); i += 1; continue
        if l.startswith("|"):
            filas = []
            while i < len(L) and L[i].startswith("|"):
                filas.append([c.strip() for c in re.split(r"(?<!\\)\|", L[i].strip().strip("|"))]); i += 1
            celdas = lambda fila, e: "<tr>%s</tr>" % "".join("<%s>%s</%s>" % (e, f(c), e) for c in fila)
            s.append("<table><thead>%s</thead><tbody>%s</tbody></table>" % (celdas(filas[0], "th"), "".join(celdas(x, "td") for x in filas[2:]))); continue
        m = re.match(r"(- |\d+\. )", l)
        if m:
            e, pat = ("ul", r"- ") if l.startswith("-") else ("ol", r"\d+\. ")
            it = []
            while i < len(L) and re.match(pat, L[i]): it.append("<li>%s</li>" % f(re.sub("^" + pat, "", L[i]))); i += 1
            s.append("<%s>%s</%s>" % (e, "".join(it), e)); continue
        if l.strip():
            p = []
            while i < len(L) and L[i].strip() and not re.match(r"(#{1,3} |```|\||- |\d+\. )", L[i]): p.append(f(L[i])); i += 1
            s.append("<p>%s</p>" % "<br>".join(p)); continue
        i += 1
    return "\n".join(s)

def montar(paginas):
    conocidos, partes = set(), []
    for vuelta in (0, 1):                       # la primera solo apunta los titulos
        partes = []
        for parte, archivos in CAPITULOS:
            cuerpo, titulos = [], []
            for a in archivos:
                base = Path(a).stem
                cuerpo.append('<section class="doc">%s</section>' % convertir((DOCS / a).read_text(encoding="utf-8"), base, conocidos, titulos))
            conocidos |= {t[1] for t in titulos}
            partes.append((parte, titulos, "\n".join(cuerpo)))
    indice = []
    for parte, titulos, _ in partes:
        indice.append('<div class="parte">%s</div>' % parte)
        for n, ident, texto in titulos:
            if n > 2 or (n == 1 and len([t for t in titulos if t[0] == 1]) == 1 and parte == "Bitácora"): continue
            if parte == "Anexo" and n == 2: continue
            indice.append('<a class="n%d" href="#%s"><span>%s</span><i></i><span>%s</span></a>' % (n, ident, html.escape(texto), paginas.get(ident, "000")))
    h = datetime.date.today()
    fecha = "%d de %s de %d" % (h.day, MESES[h.month - 1], h.year)
    return """<!doctype html><html lang="es"><meta charset="utf-8"><title>Posuying · Bitácora del proyecto</title><style>%s</style>
<div class="portada"><p class="ceja">Posuying</p><div><h1>Bitácora<br><span>del proyecto</span></h1><p>Qué se ha hecho, cómo está montado y qué queda.</p></div><p>Actualizada el %s</p></div>
<section class="indice"><h1>Índice</h1>%s</section>%s</html>""" % (CSS, fecha, "\n".join(indice), "\n".join(p[2] for p in partes))

def navegador():
    for v in ("ProgramFiles(x86)", "ProgramFiles", "LOCALAPPDATA"):
        for r in (r"Microsoft\Edge\Application\msedge.exe", r"Google\Chrome\Application\chrome.exe"):
            p = Path(os.environ.get(v, "")) / r
            if p.is_file(): return str(p)
    for n in ("google-chrome", "chromium", "microsoft-edge", "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"):
        if shutil.which(n): return shutil.which(n)
    sys.exit("Hace falta Edge o Chrome para crear el PDF.")

def imprimir(pagina, pdf, carpeta):
    pdf.unlink(missing_ok=True)
    subprocess.run([navegador(), "--headless", "--disable-gpu", "--no-first-run", "--user-data-dir=" + str(carpeta / "perfil"),
                    "--no-pdf-header-footer", "--generate-pdf-document-outline", "--print-to-pdf=" + str(pdf), pagina.as_uri()],
                   check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    if not pdf.exists(): sys.exit("El navegador no ha creado el PDF.")

def paginas_de(pdf):
    """En que pagina ha caido cada titulo: lo dicen los destinos de los enlaces del propio PDF."""
    d = pdf.read_bytes().decode("latin-1")
    objs = {int(m[1]): m[2] for m in re.finditer(r"(?:^|\n)(\d+) 0 obj\s*(.*?)\s*endobj", d, re.S)}
    orden = []
    def recorrer(n):
        o = objs[n]
        if re.search(r"/Type\s*/Pages\b", o):
            for k in re.findall(r"(\d+) 0 R", re.search(r"/Kids\s*\[(.*?)\]", o, re.S)[1]): recorrer(int(k))
        else: orden.append(n)
    raiz = next(o for o in objs.values() if re.search(r"/Type\s*/Catalog\b", o))
    recorrer(int(re.search(r"/Pages\s+(\d+) 0 R", raiz)[1]))
    num = {n: i + 1 for i, n in enumerate(orden)}
    def nombre(t):
        b = re.sub(r"#([0-9A-Fa-f]{2})", lambda m: chr(int(m[1], 16)), t)
        try: return b.encode("latin-1").decode("utf-8")
        except UnicodeError: return b
    r = {nombre(m[1]): num[int(m[2])] for m in re.finditer(r"/([^\s/\[\]<>()]+)\s*\[\s*(\d+) 0 R\s*/XYZ", d) if int(m[2]) in num}
    return r, len(orden)

def main():
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as t:
        t = Path(t); pagina, pdf = t / "bitacora.html", t / "bitacora.pdf"
        pagina.write_text(montar({}), encoding="utf-8"); imprimir(pagina, pdf, t)
        paginas, _ = paginas_de(pdf)
        texto = montar(paginas); pagina.write_text(texto, encoding="utf-8"); imprimir(pagina, pdf, t)
        finales, total = paginas_de(pdf)
        if finales != paginas: sys.exit("Las paginas del indice no cuadran.")
        if ">000<" in texto: sys.exit("Titulos sin pagina en el indice: " + ", ".join(re.findall(r'href="#([^"]+)"><span>[^<]*</span><i></i><span>000<', texto)))
        shutil.copyfile(pdf, SALIDA)
    print("%s: %d paginas, %d KB" % (SALIDA.name, total, SALIDA.stat().st_size // 1024))

main()
