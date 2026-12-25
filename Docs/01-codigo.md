# Código

Unas 42.000 líneas de C# en `Assets/_Posuying/Scripts`, más las puertas en `Assets/_Posuying/Puertas`.
No hay ensamblados propios: todo compila en `Assembly-CSharp`. Lista completa en el [catálogo](catalogo-scripts.md).

## Carpetas

| Carpeta | Contenido | Empieza por |
|---|---|---|
| `Nucleo` | Clase base de todo lo vivo y muerte con física | `Character.cs` |
| `Jugador` | Movimiento, cámara, combate, linterna, caído, espectador, aspecto y animación | `PlayerController.cs`, `NetworkPlayer.cs` |
| `Armas` | Pistola, escopeta y lo común a las armas | `Weapon.cs`, `ArmaDeFuego.cs` |
| `Inventario` | Mochila, cinturón, objetos y lo que cae al suelo | `Inventory.cs` |
| `Enemigos/Base` | Lo común a todos los enemigos | `EnemyBehaviour.cs` |
| `Enemigos/Horda` | Comunes y los dos directores de aparición | `HordeDirector.cs`, `DirectorEspeciales.cs` |
| `Enemigos/Complejos` | Los ocho enemigos especiales | Uno por archivo |
| `Sistemas` | Ruido, visión, escondites y avisos entre enemigos | `NoiseSystem.cs`, `Perception.cs` |
| `Gore` | Desmembramiento, heridas y sangre | `Desmembrable.cs` |
| `Partida` | Vidas, sala de espera, misión, tercios, reaparición y final | `MatchManager.cs`, `SalaEspera.cs` |
| `Arcade` | Mapas generados y sus reglas | `ModoArcade.cs`, `PlanoArcade.cs` |
| `Red` | Sesión online, cuentas, licencias, cambio de anfitrión y enlace con el [launcher](09-launcher.md) | `OnlineSession.cs` |
| `UI` | Menús, HUD, minimapa, chat y avisos | `MainMenuUI.cs`, `HUD.cs` |
| `Audio` | Música adaptativa, acústica, voz y sonidos sueltos | `MusicaAdaptativa.cs` |
| `Twitch` | El chat de un directo juega: votaciones, zombis con su nombre y órdenes | `ModoTwitch.cs`, `EventosTwitch.cs` |
| `Entorno` | Bruma, bosque y aspecto visual | `Bruma.cs`, `AspectoVisual.cs` |
| `Ajustes` | Controles, opciones y diferencias entre plataformas | `Controles.cs`, `GameSettings.cs` |
| `NPC` | Supervivientes controlados por la máquina | `NpcDirector.cs` |
| `Depuracion` | Pruebas automáticas y mediciones | `SondaPruebas.cs` |
| `Editor` | Menús «Posuying» que montan contenido | Ver [Unity](02-unity.md#menús-propios) |

## Quién hereda de quién

```
NetworkBehaviour
└─ Character                vida en red, daño, curación, aguante, muerte
   ├─ PlayerController      jugador
   ├─ NpcSurvivor           superviviente de la máquina
   └─ EnemyBehaviour        objetivo, NavMesh, empujón, desmembramiento
      ├─ NormalEnemy · SlowEnemy · FastEnemy · HoppingEnemy
      └─ StalkerEnemy · SoundHunterEnemy · NemesisEnemy · CowardEnemy
         TankEnemy · HunterEnemy · PsychoKillerEnemy · SpotterEnemy

MonoBehaviour
└─ Weapon                   cargador, reserva, cadencia, daño por zonas
   └─ ArmaDeFuego           botones, fogonazo, luz y sonido
      └─ Handgun · Escopeta
```

## Cómo transcurre una partida

1. `MainMenuUI` pide a `OnlineSession` crear o unirse. En local, `NetworkUI` (F1 y F2) usa 127.0.0.1.
2. `SalaEspera.AprobarConexion` comprueba versión, código de la build y licencia.
3. Fase **Sala**: los jugadores salen en el plató (`PlatoSala`), eligen aspecto y marcan LISTO. Después, **CuentaAtras** y **EnJuego**.
4. En Historia manda `MisionBomba`. En Arcade manda `ModoArcade`.
5. `MatchManager` lleva las vidas del equipo y decide la derrota. `PlayerDownedState` lleva a los caídos.
6. Final: en Historia, `FinDelJuego` carga la escena `Final` con el vídeo. En Arcade, la pantalla de `MatchHUD`, sin cambiar de escena.

### Historia

Coger la bomba en el segundo tercio, colocarla en el tercero y volver al primero en **180 s**. Quien la lleva no corre, y si cae, la suelta.
`ProgresoTercios` guarda hasta dónde ha llegado el equipo: ahí se reaparece y de ahí salen los enemigos.

### Arcade

Tres niveles. En cada uno: encontrar 2, 3 y 3 llaves, volver a la salida, aguantar la horda y salir todos.
Por la red solo viajan **semilla y nivel**: `PlanoArcade` calcula el mismo mapa en cada máquina y `MapaArcade` lo construye en la escena `Mapa`, a 1.200 m del de Historia.
Con `ModoArcade.semillaFija` se repite siempre el mismo mapa.

## Enemigos

| Enemigo | Clase | Prefab | Vida | Sale en | Qué lo define |
|---|---|---|---|---|---|
| Comunes | `NormalEnemy`, `SlowEnemy`, `FastEnemy`, `HoppingEnemy` | Normal, Comun, Lento, Rapido, Saltarin | 60 | Todos | La horda. Su vida la pone `HordeDirector.enemyHealth`, no el prefab |
| Acechador | `StalkerEnemy` | `EnemigoAcechador` | 1.000 | 1.º | Solo avanza si nadie lo mira |
| Garrador | `SoundHunterEnemy` | `EnemigoGarrador` | 1.000 | 1.º | Ciego: va al sitio del ruido |
| Némesis | `NemesisEnemy` | `EnemigoNemesis` | 1.500 | 1.º | No te suelta y sigue al equipo de tercio. Uno por partida |
| Cobarde | `CowardEnemy` | `EnemigoCobarde` | 800 | 2.º | Dispara de lejos y huye si te acercas |
| Tanque | `TankEnemy` | `EnemigoTanque` | 6.000 | 2.º | Lento y letal. No entra en interiores. Uno por partida |
| Hunter | `HunterEnemy` | `EnemigoHunter` | 700 | 3.º | Emboscado: dispara si te expones |
| Psycho-Killer | `PsychoKillerEnemy` | `EnemigoPsychoKiller` | 900 | 3.º | Francotirador, entre 25 y 70 m |
| Alertador | `SpotterEnemy` | `EnemigoAlertador` | 400 | 3.º | No ataca: te ve escondido y avisa a los demás |

**Aparición.** `HordeDirector` lleva los comunes. En Historia sigue a `RitmoHordas`: calma de 45–80 s, aviso de 5 s con aullido, horda de 12, 16 o 20 según el tercio, y respiro de 15 s.
Con cada horda llegan uno o dos especiales de `DirectorEspeciales`. En Arcade el goteo de enemigos es continuo.
Todos salen de un `EnemySpawnPoint` que nadie esté mirando y que tenga ruta hasta un jugador.

**Percepción.** Los pasos no viajan por la red: el servidor mide la velocidad de cada jugador en `PlayerNoise` y deduce el ruido. Los avisos entre enemigos van por `AlertSystem`.

## Twitch

El anfitrión escribe su canal en la sala de espera y su chat participa. No hay que iniciar sesión: el chat se lee de forma anónima.

| Pieza | Qué hace |
|---|---|
| `CableTwitch` | La conexión (WebSocket). En la web usa `Plugins/WebGL/ChatTwitch.jslib` |
| `ChatTwitch` | Entra en el canal, entiende los mensajes y vuelve a conectar si se corta |
| `EventosTwitch` | La lista de todo lo que el chat puede provocar, y cómo se leen votos y órdenes |
| `ModoTwitch` | Las reglas, en `MatchManager`. Solo el anfitrión lee el chat; lo que decide viaja a los demás |
| `PanelTwitch` | Votación, resultado y efectos en pantalla |

- **Votaciones:** cada cierto tiempo, tres opciones; se vota escribiendo 1, 2 o 3. Cuenta el último voto de cada persona.
- **Nombres:** hasta 10 zombis vivos llevan el nombre de alguien del chat, primero quien ha votado o lo ha pedido.
- **Órdenes:** `!horda`, `!niebla`, `!botiquin`... con espera entre una y otra, y por persona.
- **Tono:** suave, normal o cruel. Cambia el ritmo y cuánto molesta.
- **Moderación:** `!parar` y `!seguir`. A quien expulsan del chat se le quita el nombre del zombi.
- Con el chat activo, el código de la partida se tapa en todas partes (`ModoTwitch.Tapar`), para que no salga en el directo. Se sigue pudiendo copiar.

## Combate

| Arma | Daño | Hueco inicial | Munición |
|---|---|---|---|
| Pistola | 100 al torso | 1 | Balas |
| Escopeta | ~585–715 por cartucho a 3 m, ~400 a 10 m | 2 | Cartuchos |
| Machete | 75 (la mitad sin aliento) | Siempre disponible | — |
| Empujón | 5 y aturde 1,1 s | Con el enemigo pegado | — |

- **Zonas** (`ZonasCuerpo`, solo armas de fuego): cabeza ×2,5, corazón ×1,75, torso ×1, extremidades ×0,6, manos y pies ×0,35.
- **Machete:** con un arma en la mano, golpe rápido con la izquierda (`Golpe`, C). Con un hueco sin arma, va en la derecha y ataca con `Disparar`.
- **Desmembramiento** (`Desmembrable`): cada miembro tiene su vida. En red solo va qué miembros faltan; los trozos son de cada máquina. Sin una pierna, el enemigo se arrastra (`Arrastrarse`). Se apaga con la opción «Sangre».

## Inventario

4 huecos de cinturón y 24 de mochila. Lo guarda el servidor en `Inventory`; `InventoryPanel` es la ventana e `InventoryHUD` la barra.
Un objeto es un `ItemData` en `Datos/Items`, y por la red viaja su **posición en `ItemDatabase`**: añade los nuevos al final.
Al caer, el inventario y la munición quedan en una mochila en el suelo (`Pertenencias`). La pistola se conserva.

## Controles por defecto

| Acción | Tecla | Mando | | Acción | Tecla | Mando |
|---|---|---|---|---|---|---|
| Disparar | Clic izq. | R2 | | Interactuar | E | Norte (Y / △) |
| Apuntar | Clic der. | L2 | | Inventario | Tab | Select |
| Recargar | R | Oeste (X / □) | | Usar objeto | X | Cruceta abajo |
| Golpe | C | R3 | | Soltar objeto | G | Inventario y Norte |
| Correr | Mayús izq. | L3 | | Marcar | Q | R1 |
| Agacharse | Ctrl izq. | Este (B / ○) | | Chat | T | — |
| Saltar | Espacio | Sur (A / ✕) | | Voz | V | L1 |
| Linterna | F | Cruceta arriba | | Huecos | 1–4 y rueda | Cruceta izq. y der. |

Fijas: **Escape** menú, **H** ayuda, **8** y **9** aceptar o rechazar a quien entra tarde.
