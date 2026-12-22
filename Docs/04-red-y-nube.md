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

Si el anfitrión se va, otro jugador pasa a serlo sin perder la partida:

1. `WorldMigrationHandler` guarda cada pocos segundos una foto del mundo.
2. La foto es `WorldState`: jugadores, enemigos, recogibles, suelo, vidas, tercio y bomba.
3. En el nuevo anfitrión, `WorldRestorer` la aplica. `PersistentPlayerId` sabe de quién es cada inventario.

Netcode no trae esto hecho: **si añades estado nuevo, tienes que guardarlo tú**.

`SessionCleanup` borra las partidas fantasma que quedan si el juego se cierra de golpe. Sin eso, el jugador no puede volver a entrar en ninguna.

## Cuentas y licencias

El proyecto de Unity Cloud está en la organización `nkn505`. Necesita activados Relay, Lobby, Authentication (usuario y contraseña), Cloud Code y Cloud Save.

| Pieza | Qué hace |
|---|---|
| `Red/Cuenta.cs` | Usuario y contraseña. Obligatoria para jugar online, salvo en desarrollo |
| `Red/Licencia.cs` | Pregunta al servidor si la cuenta tiene el juego y guarda el ticket |
| `CloudCode/ComprobarLicencia.js` | Da un ticket de 30 minutos |
| `CloudCode/VerificarTicket.js` | El anfitrión comprueba el ticket de quien entra |
| `CloudCode/CanjearCodigo.js` | Canjea un código de un solo uso |
| `CloudCode/CrearCodigos.js` | Crea códigos. Solo administradores |

La explicación completa está en `Assets/_Posuying/CloudCode/ComunLicencias.txt`.
En Cloud Save se guardan la licencia, el ticket y el aspecto del personaje.

**Publicar un script:** Window › Services › Deployment, marca los nuestros y pulsa Deploy Selected. No marques `WwiseAudioWorklet.processor.js`. Si dice que están duplicados, reinicia Unity y publica sin recompilar antes.

Los scripts son públicos, como el resto del repositorio: **nunca pongas una clave en ellos**.
