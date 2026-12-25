# Unity

Unity **6000.0.44f1**, URP 17.0.4 en Forward+, espacio de color lineal. Versión del juego: 0.2.0.

## Escenas

En `Assets/_Posuying/Escenas`.

| Escena | Uso | En la build |
|---|---|---|
| `Mapa/Mapa.unity` | **La principal:** menú, sala de espera, Historia y Arcade | Sí |
| `Final/Final.unity` | Vídeo final de Historia | Sí |
| `Arranque/ArranqueWeb.unity` | Descarga los bancos de sonido antes de abrir el juego | Solo web, la añade la herramienta |
| `TestMap/TestMap.unity` | Mapa de pruebas antiguo | No |
| `TestShader/TestShader.unity` | Shader de prueba de un compañero. No tocar | No |
| `Map.unity`, `test.unity` | Restos antiguos | No |

### Qué hay dentro de `Mapa`

| Objeto | Para qué |
|---|---|
| `NetworkManager` | Red: `NetworkUI`, `OnlineSession`, `WorldRestorer` y `MatchHUD` |
| `MatchManager` | Reglas de la partida: vidas, sala, misión, tercios, chat, voz, marcadores, estadísticas, `ModoTwitch` y `ModoArcade` |
| `HordeDirector`, `DirectorEspeciales`, `NpcDirector` | Quién aparece y cuándo |
| `Canvas` | Menú y HUD. Casi todo se crea por código al arrancar |
| `SpawnsJugador`, `SpawnsEnemigos` | Puntos de aparición, separados por tercio |
| `ZonasTercio` | Cajas que marcan cada tercio |
| `MisionBomba` | Dónde se recoge y dónde se coloca la bomba |
| `Salida_Escape` | Final de Historia |
| `Teletransporte_Telecom` | Paso del edificio de telecomunicaciones al tercer tercio |
| `Mapa_1erTercio`, `2doTercio`, `3erTercio`, `Mapa_Varios` | El mapa, en FBX |
| `NavMesh`, `Luna`, `Global Volume`, `MenuCamera` | Rutas, luz, efectos y cámara del menú |
| `WwiseGlobal` | Motor de sonido |

**Cosas que no verás en la escena** porque se crean solas al arrancar: bruma (`Bruma`), pinar (`Bosque`), aspecto visual (`AspectoVisual`, `AspectoPersonajes`), música (`MusicaAdaptativa`), plató de la sala y mapa Arcade.

## Carpetas de `Assets/_Posuying`

| Carpeta | Contenido |
|---|---|
| `Scripts` | Código. Ver [Código](01-codigo.md) |
| `Prefabs/Jugador` | `Player.prefab` |
| `Prefabs/Enemigos` | 13 enemigos |
| `Prefabs/Arcade` | 34 bloques de mapa y el alijo |
| `Prefabs/Objetos` | Lo que se recoge del suelo |
| `Prefabs/Armas`, `Prefabs/NPC` | Pistola, estela de bala y supervivientes |
| `Puertas` | Puertas, portones, llaves y tarjetas, con su código |
| `Datos/Items` | Objetos del inventario y su catálogo |
| `Resources` | Ajustes y recursos que se cargan por código |
| `Arte` | Modelos, texturas, materiales y shaders |
| `Animaciones` | Animaciones y controladores de jugador y enemigos |
| `CloudCode` | Scripts del servidor de Unity |
| `Plugins/WebGL` | Pequeños trozos de JavaScript para la web |

## Ajustes que se tocan en el Inspector

| Quieres cambiar | Dónde |
|---|---|
| Ritmo y tamaño de las hordas | `Mapa` › `HordeDirector` › Ritmo |
| Vida de los comunes y máximo vivos | `HordeDirector` › `enemyHealth` (60) y `maxAlive` (30) |
| Especiales: tercio, cuántos y cada cuánto | `Mapa` › `DirectorEspeciales` |
| Daño y velocidad de un enemigo | Su prefab |
| Qué suelta un enemigo | `SueltaAlMorir`, en su prefab |
| Vidas, tiempos y reglas de la partida | `Mapa` › `MatchManager` |
| Twitch: cada cuánto se vota, esperas y zombis con nombre | `Mapa` › `MatchManager` › `ModoTwitch` |
| Bruma | `Resources/Bruma/AjustesBruma` |
| Charcos, suciedad, colores, borde de luz | `Resources/Aspecto/AjustesAspecto` |
| Desmembramiento y sangre | `Resources/Gore/AjustesGore` |
| Trajes, colores y accesorios | `Resources/Personaje/CatalogoAspecto` |
| Bloques y materiales del Arcade | `Resources/Arcade/PaletaArcade` |
| Música | Los valores por defecto de `AjustesMusica.cs`. Para tocarlos en el Inspector, crea el asset en `Resources/Musica/AjustesMusica` |

## Menús propios

En la barra de Unity, **Posuying ›**:

| Menú | Qué hace |
|---|---|
| Arcade › Generar todo | Rehace materiales, plantas y bloques del Arcade |
| Arcade › Comprobar bloques | Busca edificios que floten, piezas que se atraviesen y paredes invisibles |
| Arcade › Poner el modo en la escena Mapa | Añade `ModoArcade` a la escena |
| Armas › Montar escopeta | Materiales, objeto y arma en la mano del jugador |
| Aspecto › Activar, Desactivar, Ajustar valores | Enciende o quita el aspecto provisional |
| Enemigos › Montar director de especiales | Rehace el reparto por tercios. **Pisa lo que hubiera** |
| Entorno › Generar árboles, Generar bosque | Pinar de alrededor. Repetir «Generar bosque» si cambia el mapa |
| Gore › Montar recursos | Prepara mallas y materiales. Repetir al añadir un enemigo |
| Iluminación › Noche con luna | Convierte la escena abierta en noche |
| Launcher › Preparar versión | Deja lista una versión de Windows para publicarla ([guía](09-launcher.md#publicar-una-versión)) |
| Jugador › Poner texturas al jugador | Materiales de cuerpo y brazos |
| Mapa de Historia › Aplicar, Quitar, Rehacer, Repintar suelo | Texturas provisionales del mapa |
| Multiplataforma › … | Comprobar, preparar, compilar y publicar |
| Partida › Montar Twitch | Añade `ModoTwitch` a la escena y ajusta la altura de las barras de vida |
| Partida › Montar teletransporte | Paso al tercer tercio |
| Personaje › Generar catálogo de aspecto | Trajes y retratos de la taquilla |
| Puertas › … | Añadir puertas y montar portones con tarjeta |
| Rehornear NavMesh, Colocar edificios en TestMap | Solo para `TestMap` |
| Sala › Generar plató | Rehace el plató de la sala. **Pisa los retoques a mano** |

En **NKN ›** están las herramientas de animación del jugador.

## Capas

`PlayerBody`, `LocalPlayerBody` (tu cuerpo, que tu cámara no ve), `FPArms` (brazos en primera persona) y `Ragdoll`.
Los triggers grandes (zonas, escondites, objetos del suelo) van en **Ignore Raycast**: si no, paran las balas.

## Gráficos

- Dos niveles de calidad: **PC** (Windows, Mac, Linux) y **Mobile** (Android y web). Sus ajustes están en `Assets/Settings`.
- La cámara de los brazos usa un renderer propio (`PC_Renderer_Manos`, `Mobile_Renderer_Manos`) sin bruma ni sombras de contacto. Si añades un efecto de pantalla, ponlo solo en el renderer principal o se calculará dos veces.
- Bruma: pase propio (`BrumaVolumen.cs` y `Resources/Bruma/BrumaVolumen.shader`) que se añade solo a la cámara al jugar. No está en los renderers ni usa Volumes. En la web, solo niebla normal. Júzgala en una build, con [`-fotosbruma`](05-builds-y-pruebas.md#fotos-de-la-bruma).
- El mapa no tiene coordenadas de textura: se pinta con el shader «Posuying/Arcade Superficie» (`Arte/Arcade/Shaders`), que proyecta la textura desde tres lados.

**Referencia de rendimiento** (build a 1080p, RTX 3060 y Ryzen 5 5600, FPS medios):

| Enemigos vivos | 0 | 30 | 75 |
|---|---|---|---|
| Historia | 254 | 236 | 142 |
| Arcade | 228 | 211 | 151 |

## Paquetes principales

Netcode for GameObjects 2.13.1, Multiplayer Services 2.3.0, Authentication 3.7.3, Cloud Code 2.10.4, Cloud Save 3.4.2, AI Navigation 2.0.11, Input System 1.13.1, Cinemachine 3.1.7, ProBuilder 6.0.7 y MCP for Unity (deja que una IA maneje el editor).
