# Red y nube

## Cómo está montado

- **Netcode for GameObjects** con un jugador de anfitrión (hace de servidor). Hasta 4 jugadores.
- **Relay y Lobby** de Unity a través de `OnlineSession`: crear, buscar, entrar por código. No hay que abrir puertos.
- **Local** (`NetworkUI`, F1 y F2): conexión directa a 127.0.0.1:7777, sin internet.

| Plataforma | Protocolo con Relay |
|---|---|
| PC y móvil | DTLS (UDP) |
| Navegador | WSS (WebSocket) |

Relay los mezcla en la misma partida, así que hay **juego cruzado**. No pongas WSS en PC: el invitado se queda sin recibir datos y se cae a los 30 s ([detalle](07-trampas.md#red)).
Contrapartida: desde una red que bloquee UDP no se puede jugar online en PC.

El servidor de Relay se elige por cercanía. En la web, por la zona horaria del navegador (`Plugins/WebGL/ZonaHoraria.jslib`).

## Quién manda

- **El servidor** decide vida, daño recibido, inventario, enemigos, puertas, vidas y misión.
- **Cada jugador** controla su movimiento y su linterna.
- El daño de las armas (zona y cantidad) lo calcula quien dispara y se lo pide al servidor.
- Son **locales** de cada máquina: sangre, trozos, minimapa, bruma, bosque y música.

## Quién puede entrar

`SalaEspera.AprobarConexion` rechaza a quien tenga:

1. Otra **versión** del juego.
2. Otra **huella** de build. `Editor/HuellaBuild.cs` calcula una huella del código al compilar. El editor y las builds de desarrollo no la comprueban.
3. Una cuenta **sin licencia**, en partidas online.

## Cambio de anfitrión

Si el anfitrión se va, otro jugador pasa a serlo sin perder la partida. Lo que se conserva sale de tres sitios:

| Qué | De dónde sale |
|---|---|
| Fase, vidas, tercio, misión, puertas, llaves y mapa del Arcade | De la propia máquina del nuevo anfitrión: los objetos de la escena guardan lo último que mandó el anterior |
| Enemigos, inventarios, objetos del suelo y marcador | De la foto (`WorldState`) que el anfitrión manda a todos cada 4 s, y también al salir. Cada máquina guarda la última y `WorldRestorer` la aplica |
| Sitio, munición y arma en la mano de cada jugador | De la máquina de cada uno (`NetworkPlayer`) |

Como los objetos de la escena guardan sus valores aunque se apague la red, cada uno decide al aparecer en el servidor:

- `OnlineSession.SigueLaPartida` es verdadero: **la partida sigue**, se queda con lo que tenía.
- Es falso: **partida nueva**, se pone a cero.

El modo (Historia o Arcade) va escrito en la sesión. Lo elegido en el menú solo vale para quien crea la partida.

No uses `SessionMigrated` ni `IsMigrating` para esto: el aviso llega un par de segundos después de que los objetos hayan aparecido.

El SDK también guarda la foto en la nube de Unity (`WorldMigrationHandler`), pero es solo la reserva para quien estaba entrando en ese momento: a veces falla la subida o la descarga.

Si el anfitrión sale por el menú, el corte dura unos 2 s (5 s para los que no pasan a ser anfitrión). Si su juego se cierra de golpe, Unity tarda unos 16 s en nombrar a otro.

Netcode no trae nada de esto hecho: **si añades estado nuevo, tienes que conservarlo tú** ([receta](06-recetas.md#añadir-algo-que-sobreviva-al-cambio-de-anfitrión)).

`SessionCleanup` borra las partidas fantasma que quedan si el juego se cierra de golpe. Sin eso, el jugador no puede volver a entrar en ninguna.

## Cuentas y licencias

El proyecto de Unity Cloud está en la organización `nkn505`. Necesita activados Relay, Lobby, Authentication (usuario y contraseña), Cloud Code y Cloud Save.

| Pieza | Qué hace |
|---|---|
| `Red/Cuenta.cs` | Usuario y contraseña. Obligatoria para jugar online, salvo en desarrollo |
| `Red/Licencia.cs` | Pregunta al servidor si la cuenta tiene el juego y guarda el ticket |
| `Red/Lanzador.cs` | En Windows, recoge la sesión iniciada en el [launcher](09-launcher.md#cómo-pasa-la-sesión-al-juego) |
| `CloudCode/ComprobarLicencia.js` | Da un ticket de 30 minutos |
| `CloudCode/VerificarTicket.js` | El anfitrión comprueba el ticket de quien entra |
| `CloudCode/CanjearCodigo.js` | Canjea un código de un solo uso |
| `CloudCode/CrearCodigos.js` | Crea códigos. Solo administradores |

Hoy, sin licencia no se puede jugar online. La idea es que el juego sea gratis hasta cierto punto, pero falta decidir los límites ([estado](08-estado.md#falta-hacer)).

La explicación completa está en `Assets/_Posuying/CloudCode/ComunLicencias.txt`.
En Cloud Save se guardan la licencia, el ticket y el aspecto del personaje.

**Publicar un script:** Window › Services › Deployment, marca los nuestros y pulsa Deploy Selected. No marques `WwiseAudioWorklet.processor.js`. Si dice que están duplicados, reinicia Unity y publica sin recompilar antes.

Los scripts son públicos, como el resto del repositorio: **nunca pongas una clave en ellos**.
