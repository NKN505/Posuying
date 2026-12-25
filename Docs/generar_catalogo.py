# Rehace Docs/catalogo-scripts.md con el comentario de cabecera de cada script.
# Uso, desde la raiz del proyecto:  python Docs/generar_catalogo.py
import glob, os, re

RAICES = ["Assets/_Posuying/Scripts", "Assets/_Posuying/Puertas"]

# Scripts sin comentario de cabecera (o con uno que no explica la clase)
A_MANO = {
    "Weapon.cs": "Clase base de todas las armas: cargador, municion de reserva, cadencia, dano por zonas y como se sostiene (WeaponGrip).",
    "ZonasCuerpo.cs": "Dano por localizacion: sabe que parte del cuerpo cruza un disparo (cabeza, corazon, torso, extremidades, manos y pies) y su multiplicador.",
    "EnemyBehaviour.cs": "Clase base de TODOS los enemigos: objetivo mas cercano, persecucion por NavMesh, rutas imposibles, dano, empujon, aturdimiento y muerte.",
    "EnemyHealthBar.cs": "Barra de vida sobre la cabeza del enemigo, siempre girada hacia la camara.",
    "FastEnemy.cs": "Comun rapido de la horda.",
    "NormalEnemy.cs": "Comun normal de la horda. Lo usan EnemigoNormal y EnemigoComun.",
    "SlowEnemy.cs": "Comun lento de la horda.",
    "HoppingEnemy.cs": "Comun saltarin: avanza a saltos moviendose el mismo (el NavMeshAgent solo calcula la ruta).",
    "RitmoHordas.cs": "Fases de la horda en Historia (calma, aviso, horda y respiro) y todos sus numeros. Se ajusta en HordeDirector > Ritmo.",
    "MisionBomba.cs": "La mision de Historia: coger la bomba (2.o tercio), colocarla (3.er tercio) y escapar por el primero antes de que explote.",
    "AlertSystem.cs": "Avisos entre enemigos: uno te ve y los demas saben donde. Pizarra que se consulta, sin eventos.",
    "NoiseSystem.cs": "Ruidos del mundo (pasos, disparos, golpes) con posicion y alcance. Los enemigos que oyen consultan aqui.",
    "ItemData.cs": "Ficha de un objeto del inventario (ScriptableObject): nombre, icono, tipo, cuanto se apila, si se conserva al caer.",
    "ObjetoSoltado.cs": "Algo tirado en el suelo (municion, cartuchos, botiquin, mochila) que se recoge al pasar por encima.",
    "ArmsSwayAndBob.cs": "Balanceo de los brazos en primera persona al andar y al girar la camara.",
    "FirstPersonCamera.cs": "Camara en primera persona: giro con raton, mando o dedo.",
    "PlayerCombat.cs": "Cuerpo a cuerpo: tajo del machete y empujon a los enemigos pegados.",
    "PlayerController.cs": "Movimiento del jugador: andar, correr, agacharse, saltar, trepar, aguante, caidas y pasos.",
    "Character.cs": "Clase base de jugadores, enemigos y NPC: vida en red, dano, curacion, aguante y muerte.",
    "IPassiveRegenerator.cs": "Interfaz de quien regenera algo con el tiempo (la implementa PlayerController).",
    "HUD.cs": "HUD propio: vida, aguante, municion, arma, reticula y objetivo (ObjetivoHud) que mandan Historia o Arcade.",
    "Desmembrable.cs": "Corta miembros de un enemigo: vida por miembro, corte de la malla, munon y trozo que cae.",
    "WwiseRoomAcoustics.cs": "Acustica de interiores: decide si un punto esta fuera o en una sala pequena, mediana o grande y lo manda al Aux Bus de Wwise.",
    "Weapon-1.cs": "Archivo duplicado vacio. Se puede borrar.",
    "TestAnim.cs": "Prueba antigua de animaciones. No se usa.",
    "EnemySpawnPoint.cs": "Punto donde pueden aparecer enemigos: lejos, fuera de la vista de todos y con ruta hasta un jugador.",
    "KeyData.cs": "Ya no se usa (las llaves son Key.cs). Se puede borrar.",
    "Door.cs": "Puerta simple o doble: se abre sola al acercarse un jugador y, si esta cerrada, solo a quien lleve su llave.",
    "Key.cs": "Llave que se recoge del mundo.",
    "Tarjeta.cs": "Tarjeta de acceso que se recoge del mundo.",
    "PuertaTarjeta.cs": "Porton que se abre con la tarjeta de su color, solo desde un lado, y se queda abierto.",
    "MensajePantalla.cs": "Mensaje grande en el centro de la pantalla que se desvanece solo.",
    "RecolocarPuertas1erTercio.cs": "Devuelve las 30 puertas del primer tercio a sus posiciones guardadas (menu Posuying > Puertas).",
    "RestaurarPuertas1erTercio.cs": "Escribe en Temp un JSON con el estado de las puertas del primer tercio. Solo lee.",
    "MainMenuUISala.cs": "La parte de MainMenuUI que dibuja la sala de espera y la taquilla.",
    "MainMenuUITwitch.cs": "La parte de MainMenuUI que dibuja la tarjeta y el panel de Twitch en la sala de espera.",
}

def descripcion(ruta):
    nombre = os.path.basename(ruta)
    if nombre in A_MANO:
        return A_MANO[nombre]
    lineas = open(ruta, encoding="utf-8-sig", errors="replace").read().splitlines()
    clase = os.path.splitext(nombre)[0].split(".")[0]
    fin = next((i for i, l in enumerate(lineas)
                if re.search(r"\b(class|struct|enum|interface)\s+" + re.escape(clase) + r"\b", l)
                and not l.strip().startswith("//")), None)
    if fin is None:
        return ""
    i = fin - 1
    while i >= 0 and (lineas[i].strip().startswith("[") or not lineas[i].strip()):
        i -= 1
    bloque = []
    while i >= 0 and lineas[i].strip().startswith("//"):
        bloque.insert(0, re.sub(r"</?\w+[^>]*>", "", lineas[i].strip().lstrip("/")).strip())
        i -= 1
    parrafo = []
    for l in bloque:
        if not l:
            if parrafo: break
            continue
        parrafo.append(l)
    texto = " ".join(parrafo)
    if len(texto) > 260:
        corte = max(texto.rfind(". ", 0, 260), texto.rfind(": ", 0, 260))
        texto = texto[:corte + 1] if corte > 60 else texto[:257] + "..."
    return texto.rstrip(":").replace("|", "\\|")

def main():
    salida = ["# Catálogo de scripts", "",
              "Generado con `python Docs/generar_catalogo.py`: no lo edites a mano. "
              "El texto sale del comentario de cabecera de cada script.", ""]
    grupos = {}
    for raiz in RAICES:
        for r in sorted(glob.glob(raiz + "/**/*.cs", recursive=True)):
            r = r.replace("\\", "/")
            grupos.setdefault(os.path.dirname(r), []).append(r)
    faltan = []
    for carpeta in sorted(grupos):
        salida += ["## " + carpeta.replace("Assets/_Posuying/", ""), "", "| Script | Qué hace |", "|---|---|"]
        for r in grupos[carpeta]:
            d = descripcion(r)
            if not d: faltan.append(r)
            salida.append("| [%s](../%s) | %s |" % (os.path.basename(r), r.replace(" ", "%20"), d or "(sin comentario de cabecera)"))
        salida.append("")
    open("Docs/catalogo-scripts.md", "w", encoding="utf-8", newline="\n").write("\n".join(salida))
    print(sum(len(v) for v in grupos.values()), "scripts;", "sin descripcion:", faltan)

main()
