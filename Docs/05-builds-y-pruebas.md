# Builds y pruebas

## Compilar

Menú **Posuying › Multiplataforma › Compilar**. El resultado queda en `Builds/<plataforma>`.

| Plataforma | Notas |
|---|---|
| Windows | Para probar. La que se publica se hace con [Launcher › Preparar versión](09-launcher.md#publicar-una-versión) |
| Android | Unity muestra el aviso «Unsupported Input Handling»: pulsa **Yes** o se queda esperando. Unos 220 MB |
| Web | Texturas a 512 px. La primera escena descarga los sonidos |
| Mac, Linux | Hay que instalar su módulo en Unity Hub. Linux no tiene bancos de sonido |

**Compila siempre desde ese menú.** Cambia primero la plataforma activa del editor; si no se hace, los efectos de pantalla salen vacíos y la web se ve lisa o en negro.

«Comprobar que compila en todas» revisa el código para cada plataforma sin cambiar de plataforma.

Para probar entre varios, todos con **la misma build**: se rechaza a quien tenga otro código.

### Web

- Servidor local: `python .claude/servidor_web.py 5180 Builds/Web` y abre `http://localhost:5180`. No vale uno cualquiera: hacen falta las cabeceras COOP y COEP para el sonido.
- En Vercel, esas cabeceras las pone el `vercel.json` que genera la herramienta de publicar.
- Publicación: Posuying › Multiplataforma › Publicar web en Vercel. Prepara `Builds/WebVercel`.

## Probar con dos copias en el mismo PC

El juego acepta argumentos (`Depuracion/SondaPruebas.cs`). Usa un `-profile` distinto en cada copia. Sin ellos no cambia nada.

| Argumento | Qué hace |
|---|---|
| `-autohost` / `-autocliente` | Crea una partida local o se une a ella |
| `-sala` | Pasa por la sala de espera en vez de saltársela |
| `-autolisto` | El invitado marca LISTO |
| `-online <fichero>` | Crea una partida por internet y escribe el código en el fichero |
| `-codigo <CÓDIGO>` | Se une a una partida por internet |
| `-empezar` | El anfitrión empieza cuando hay dos jugadores |
| `-region <región>` | Fuerza el servidor de Relay |
| `-salira <segundos>` | El invitado se va pasado ese tiempo |
| `-sonda <fichero>` | Apunta lo que esa copia ve de los demás |

### Pruebas automáticas

```
# Historia entera: llaves, 67 puertas, bomba, final y segunda partida (~70 s)
Posuying.exe -autohost -sala -pruebahistoria a.txt
Posuying.exe -autocliente    -pruebahistoria b.txt

# Arcade entero: mapas iguales, tres niveles, final y «Jugar otra vez»
Posuying.exe -autohost -sala -pruebaarcade a.txt
Posuying.exe -autocliente    -pruebaarcade b.txt
```

Las dos teletransportan a los jugadores: no comprueban que se pueda llegar a pie.

```
# Cambio de anfitrión, por internet (~95 s). Arranca primero la que crea la partida
Posuying.exe -pruebarelevo C:\pruebas -caso arcade -profile pruebaA -crea
Posuying.exe -pruebarelevo C:\pruebas -caso arcade -profile pruebaB
```

Cada copia deja en esa carpeta un `.txt` que acaba en `HECHO fallos=0`, y capturas. Con `-jugadores 3` en todas, espera a dos invitados.

| `-caso` | Qué comprueba |
|---|---|
| `arcade`, `historia` | Se va el anfitrión, vuelve, y luego se va el segundo |
| `cuelgue` | El juego del anfitrión se cierra de golpe |
| `sala`, `derrota` | Se va en la sala de espera o en la pantalla de derrota |
| `nueva` | Una sola copia: una partida nueva no hereda nada de la anterior (`-crea -jugadores 1`) |

Con `-twitch` en las dos (casos `arcade` e `historia`), comprueba además que el chat sigue encendido con el mismo canal y los mismos ajustes.

La consola puede mostrar «Upload migration data failed»: es la nube de Unity y no afecta al resultado.

### Twitch

```
# Partida con un chat inventado: votos, todas las órdenes, nombres y moderación (~2 min)
Posuying.exe -autohost -sala [-arcade] -pruebatwitch a.txt
Posuying.exe -autocliente    [-arcade] -pruebatwitch b.txt

# Un canal de verdad, 25 s. Solo cuenta mensajes: no guarda nombres ni textos
Posuying.exe -pruebachat <canal> c.txt
```

Con `-segundos 720` comprueba que aguanta: Twitch saluda cada 5 minutos y corta a quien no contesta. Con `-servidor ws://127.0.0.1:8770` se conecta a un servidor propio, para probar cortes.

En la web, con una build de desarrollo: `index.html?pruebachat=<canal>`, y mira la consola del navegador.

### Rendimiento

```
Posuying.exe -autohost -medir medidas.txt               # coste de cada efecto (~90 s)
Posuying.exe -autohost [-arcade] -medirhorda horda.txt  # FPS con la horda viva (~1 min)
```

`-solo bruma` mide solo los efectos con esa palabra en el nombre. `-medir` siempre va en Historia.

Ponen la gráfica al 100 %. Mide siempre en una build: en el editor los números no sirven.

### Fotos de la bruma

```
Posuying.exe -fotosbruma C:\fotos [-arcade]
```

Fotos del menú, la sala y la partida, siempre desde los mismos sitios, para comparar un antes y un después (~1 min). Con `-arcade` usa siempre el mismo mapa y añade una foto de cada parcela. Acaba al aparecer `fin.txt`.

## Comprobaciones automáticas en GitHub

En cada subida a `dev` o `main`, y en cada pull request, GitHub repasa el proyecto en un par de minutos. El resultado sale en la pestaña **Actions**; si algo falla, avisa por correo a quien lo subió.

| Qué busca | Qué evita |
|---|---|
| Archivos de `Assets` sin su `.meta`, o identificadores repetidos | Que a los demás se les rompan las referencias |
| Conflictos de git a medias | Escenas que no abren y código que no compila |
| Claves privadas y tokens (GitHub, Google, AWS…) | Publicarlos: el repositorio es público |
| Audio, modelos e imágenes fuera de Git LFS | Que el repositorio engorde para siempre |
| Prefabs de red sin registrar o con la raíz apagada | Enemigos y objetos invisibles para los invitados |
| Ajustes gráficos con otro nombre en el launcher | Que dejen de hacer efecto |
| Catálogo de scripts sin rehacer y enlaces rotos | Documentación vieja |
| Que el launcher compile | Enterarse el día de publicarlo |

Lo mismo en tu PC, antes de subir (8 s): `git add` de lo tuyo y `python .github/revisar.py`.

**No compila el juego:** habría que descargar 4 GB de Git LFS cada vez, con cuota, y guardar allí una licencia de Unity. Las builds se hacen en el PC.

Está en `.github/revisar.py` y `.github/workflows/revision.yml`.

## Qué probar según lo que toques

| Cambio | Prueba mínima |
|---|---|
| Red, sala o licencias | Dos copias **por internet** (`-online` y `-codigo`) más de un minuto |
| Algo que se guarda durante la partida | El cambio de anfitrión (`-pruebarelevo`), en Historia y en Arcade |
| Reglas de Historia o Arcade | Su prueba automática |
| Bloques del Arcade | Posuying › Arcade › Comprobar bloques, y las fotos con `-arcade` |
| Launcher | Instalar, parar a medias, actualizar, mover y jugar, con un [servidor de pruebas](09-launcher.md#probarlo-sin-publicar) |
| Gráficos o shaders | Build de PC y build web |
| Inventario u objetos | Dos copias: recoger a la vez, caer y salir de la partida |
