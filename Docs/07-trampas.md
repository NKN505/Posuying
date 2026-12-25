# Trampas

Fallos que ya costaron horas. Mira aquí antes de investigar.

## Red

| Síntoma | Causa y solución |
|---|---|
| Un invitado de PC se cae a los 30 s, solo por internet | WSS en PC: Unity Transport 2.7.3 pierde datos en el arranque. PC va por DTLS |
| No se crea la partida, o no entra nadie | Cloudflare WARP u otra VPN activa. Míralo antes que el código |
| Un jugador no puede entrar en ninguna partida | Quedó dentro de una partida fantasma. Lo limpia `SessionCleanup` |
| Enemigos invisibles que hacen daño, solo en el invitado | La raíz del prefab está guardada desactivada |
| El prefab del jugador deja de reconocerse en red | Editarlo por código cambió su `GlobalObjectIdHash`. Vuelve a guardarlo cargado como asset |
| «No tiene el juego» o versiones mezcladas en la web | Página antigua en caché. Borra los datos del sitio |
| Al irse el anfitrión, el Arcade se vuelve Historia o se regresa a la sala | El aviso `SessionMigrated` llega cuando los objetos ya han aparecido. Usa `OnlineSession.SigueLaPartida` |
| Tras el cambio de anfitrión faltan inventarios y enemigos | La foto de la nube de Unity falla a veces. La buena es la que manda el anfitrión por la partida (`WorldRestorer`) |
| Un fallo del cambio de anfitrión no sale en la prueba | Se simuló en local. Solo vale por internet, con `-pruebarelevo` |
| El chat de Twitch dice que el canal no existe, y existe | Por WebSocket, Twitch solo atiende la primera orden de cada mensaje. `CAP`, `NICK` y `JOIN` van por separado |
| Alguien se queda en «Entrando en la partida…», sin error, y ya no puede ni reintentarlo | Sin arreglar: hay que reiniciar el juego. Si el Relay no contesta a la petición de entrar, Unity Transport 2.7.3 espera sin límite. Pasó una vez, al volver a entrar tras un cambio de anfitrión |
| Una partida nueva empieza con las vidas, las puertas o la derrota de la anterior | Las `NetworkVariable` de la escena conservan su valor al apagar la red. Ponlas a cero si no `SigueLaPartida` |

## Builds

| Síntoma | Causa y solución |
|---|---|
| La web se ve lisa, negra o da «memory access out of bounds» | Se compiló con el editor en otra plataforma y los efectos quedaron vacíos. Usa el menú de compilar |
| En la web no se ve nada opaco | El nivel de calidad PC estaba incluido en la web. Tiene que estar excluido |
| En la build las cosas salen sin niebla, recortadas contra un gris liso, y en el editor no | Unity quitó esa variante de los sombreadores. En Project Settings › Graphics › Fog Modes tiene que estar «Exponential Squared», la que pone `Bruma.cs`. El menú de compilar lo deja así |
| La build de Android no avanza | Hay un aviso de Unity esperando: pulsa Yes |
| Android falla por serialización | Campos guardados dentro de `#if UNITY_ANDROID` |
| Una build lanzada por código usa scripts viejos | Unity aún no había recargado. Espera a que termine de compilar |
| El launcher dice «Falta un archivo en GitHub» | Se borró una versión antigua que aún se usa. Prepara otra a mano con `Publicador` y la opción `-completa`, que rehace todos los paquetes |
| Un cambio en el launcher no le llega a quien ya lo tiene | Se publicó sin subir `<Version>` en `PosuyingLauncher.csproj` |

## Enemigos

| Síntoma | Causa y solución |
|---|---|
| Se ve la barra de vida pero no el modelo | El Animator deja de mover huesos fuera de vista. `AlwaysAnimate`, ya puesto en `EnemyBehaviour` |
| Andan a tirones | `autoRepath` repite una ruta imposible. `EnemyBehaviour` recorta el destino al último punto alcanzable |
| Las balas atraviesan la cabeza | Con el enemigo vivo, los colliders de los huesos están apagados. `ZonasCuerpo` los cruza a mano; revisa los nombres de los huesos |
| El cadáver se estira | Hay que mover la raíz del ragdoll, no la pelvis |
| Trozos cortados con tamaño erróneo | `BakeMesh(malla, true)` quita la escala. En modelos escalados usa `false` |
| Las balas chocan con algo invisible | Un trigger fuera de la capa Ignore Raycast |

## Editor y datos

| Síntoma | Causa y solución |
|---|---|
| Cambio un valor en el código y no pasa nada | El valor viejo está guardado en el prefab o la escena. Cámbialo allí |
| El menú o la red se rompen a mitad de partida | Se recompiló en Play. Para antes de editar |
| Un edificio del Arcade flota | El modelo lleva los cimientos por debajo de la línea del suelo. Ajusta su `hundir` en `GenerarArcade.cs` |
| Prefabs rosas tras tocar materiales del mapa | Apuntaban a un material interno del FBX. Reasígnalos |
| Los blancos translúcidos se ven grises | El proyecto usa color lineal. Usa grises casi opacos |
| Degradados invertidos | `Mathf.SmoothStep(a, b, t)` interpola de a a b; no es el `smoothstep` de los shaders |
| Un material cambiado por código se ve mal solo en la build | Esa variante del shader no se incluyó. No cambies keywords en marcha |
| Unity no responde tras cambiar de rama | Hay un aviso de escena modificada en pantalla. Pulsa Reload |
| Un menú no hace nada hasta que vuelves a Unity | `EditorApplication.delayCall` espera a que el editor esté delante. Usa `EditorApplication.update` una sola vez |

## Cómo investigar

Mira primero `Player.log` (build) o `Editor.log` (editor) y **mide** antes de proponer una causa. La mayoría de estos fallos se alargaron por suponer.
