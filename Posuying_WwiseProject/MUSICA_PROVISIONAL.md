# Música provisional (CC0)

Hasta que estén las composiciones de verdad, la música adaptativa usa pistas
con licencia **CC0** (dominio público) sacadas de OpenGameArt. CC0 permite
usarlas, modificarlas y redistribuirlas sin pedir permiso ni citar al autor;
aun así se apuntan aquí para saber qué hay que sustituir.

Archivos: `Originals/SFX/Mus_<Identidad>_Calle_<Estado>.wav` (32 kHz, estéreo).
Las pistas de más de 93 s se han recortado a 90 s con fundido cruzado para que
hagan bucle sin salto.

**Interior** y **Especial** usan el mismo archivo que **Calle**, con un filtro
paso-bajo en la pista de Wwise (`Lowpass` 30 y 45), para que suene apagado,
"tras las paredes". Al poner las composiciones reales, se importa un audio
distinto en cada pista y se pone el `Lowpass` a 0.

| Identidad | Estado | Pista | Autor | Página |
|---|---|---|---|---|
| Urbano | Exploración | Empty City | yd | https://opengameart.org/content/emptycity-background-music |
| Urbano | Alerta | Eyes in the Shadows (loop) | Tsorthan Grove | https://opengameart.org/content/eyes-in-the-shadows |
| Urbano | Combate | Hunter-Class Lifeform | vitalezzz | https://opengameart.org/content/hunter-class-lifeform |
| Urbano | Peligro | Insistent | yd | https://opengameart.org/content/insistent-background-loop |
| Pueblo | Exploración | Post Apocalyptic Wastelands | Juhani Junkala (SubspaceAudio) | https://opengameart.org/content/horror-atmosphere |
| Pueblo | Alerta | Trepidation (loop) | Tsorthan Grove | https://opengameart.org/content/trepidation |
| Pueblo | Combate | Zombies Are Coming | yd | https://opengameart.org/content/zombies-march |
| Pueblo | Peligro | Panic | Breadman | https://opengameart.org/content/panic-mode |
| Militar | Exploración | Ruined City Theme | CleytonKauffman | https://opengameart.org/content/ruined-city-theme |
| Militar | Alerta | Sabotage (tense loop) | Tsorthan Grove | https://opengameart.org/content/sabotage |
| Militar | Combate | Machines (loop) | Tsorthan Grove | https://opengameart.org/content/machines |
| Militar | Peligro | Danger Escape | Fupi | https://opengameart.org/content/danger-escape |

Cuatro pistas están retocadas con `FuentesArte/Audio/igualar_musica.py`, porque
tenían pasajes casi mudos que sonaban a corte al entrar: Urbano Peligro y Pueblo
Exploración (subidos los pasajes flojos), Militar Peligro y Pueblo Combate
(quitado el fundido final a silencio). El volumen de cada `PL_...` está ajustado
para que cada sección suene un poco más fuerte que la anterior.

## Transiciones

Wwise mira las reglas de abajo arriba, así que van de lo general a lo concreto.

| Cambio | Cuándo | Sale / entra | Empieza por |
|---|---|---|---|
| A Combate o Peligro | siguiente pulso | 2 s / 1 s | el principio |
| A Alerta | siguiente compás | 4 s / 3 s | donde se quedó |
| Peligro → Combate | siguiente compás | 4 s / 3 s | donde se quedó |
| Combate → Alerta | siguiente compás | 5 s / 4 s | donde se quedó |
| A Exploración | siguiente compás | 6 s / 5 s | donde se quedó |
| Calle ↔ Interior ↔ Especial | siguiente pulso | 3 s / 3 s | el mismo punto |
| Cambio de tercio | siguiente compás | 6 s / 5 s | el principio |

**Con las composiciones definitivas:** si las 4 secciones de una canción tienen el
mismo tempo y la misma duración, conviene poner *Destination Sync To* en
*Same Time as Playing Segment* también entre secciones: la canción sigue por
donde iba y solo cambia la intensidad. El tempo del contenedor (100 BPM) tiene
que ser el real para que "pulso" y "compás" coincidan con la música.
