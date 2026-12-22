# Wwise

Wwise **2025.1.11** (build 9262). Proyecto: `Posuying_WwiseProject/Posuying_WwiseProject.wproj`.

## Dónde está cada cosa

| Qué | Dónde |
|---|---|
| Audios originales | `Posuying_WwiseProject/Originals/SFX` (por Git LFS) |
| Bancos generados | `Posuying_WwiseProject/GeneratedSoundBanks/{Windows,Web,Mac,Android}` |
| Copia dentro del juego | `Assets/StreamingAssets/Audio/GeneratedSoundBanks`. La hace la integración antes de cada build |
| Ajustes de la integración | `Assets/WwiseSettings.xml` |
| Referencias a eventos en Unity | `Assets/Wwise/ScriptableObjects` (automático) |
| Origen y licencia de lo provisional | `MUSICA_PROVISIONAL.md`, `GORE_PROVISIONAL.md` y `ESCOPETA_PROVISIONAL.md`, en el proyecto de Wwise |

Plataformas del proyecto: Windows, Mac, Android y Web. No hay bancos de **Linux**: esa build saldría sin sonido.

## Eventos

| Work Unit | Eventos |
|---|---|
| Default | `Play_Player_Jog`, `Play_Player_Sprint`, `Play_Ambience_City`, `Play_Menu_Music`, `Stop_Menu_Music`, `Play_UI_Menu_Hover`, `Play_UI_Menu_Click`, `Play_UI_Menu_Start`, `Play_Pistol_Shot`, `Play_Last_Bullet_01`, `Play_Last_Bullet_02`, `Play_Body_Impact`, `Play_Pistol_HitMarker`, `Play_Pistol_Reload_Animation`, `Play_Pistol_Dryfire`, `Play_Horda_Aviso` |
| Escopeta | `Play_Escopeta_Disparo`, `Play_Escopeta_Recarga`, `Play_Escopeta_Seco`, `Play_Escopeta_Sacar` |
| Gore | `Play_Gore_Corte`, `Play_Machete_Aire`, `Play_Machete_Corte`, `Play_Machete_Salpicadura`, `Play_Machete_Empujon` |
| Musica | `Play_Musica`, `Stop_Musica` |

## Buses

```
Main Audio Bus
├─ SFX
├─ Ambience
├─ Music
├─ UI
├─ AB_Room_Small · AB_Room_Medium · AB_Room_Large   (interiores)
└─ AB_Street                                         (exterior)
```

`WwiseRoomAcoustics.cs` mide si hay techo y el tamaño de la sala, y manda cada sonido a su Aux Bus.
El Switch `SG_Environment` (`Inside`, `Outside`) elige la variante seca o con cola de los disparos.

## Música adaptativa

El código (`MusicaAdaptativa.cs`) solo pone tres States. Wwise decide qué suena y cómo se funde.

| State Group | Valores | Quién lo decide |
|---|---|---|
| `Musica_Estado` | Exploracion, Alerta, Combate, Peligro | Enemigos cerca, disparos y vida del jugador |
| `Musica_Identidad` | Urbano, Pueblo, Militar | El tercio del mapa |
| `Musica_Lugar` | Calle, Interior, Especial | Si hay techo. `Especial`, solo con una `ZonaMusical` |

Son 3 identidades × 3 lugares = **9 composiciones**, cada una con 4 secciones. En Wwise:
`MSC_Musica` › `MSC_<Identidad>_<Lugar>` › `PL_<Identidad>_<Lugar>_<Estado>`.

Hoy suenan 12 pistas CC0 provisionales: Interior y Especial repiten la de Calle con un filtro que la apaga. La tabla de transiciones está en `MUSICA_PROVISIONAL.md`.

**Para poner las composiciones definitivas:** importa cada audio en su `PL_...`, quita el `Lowpass` de Interior y Especial y ajusta el tempo del contenedor (ahora 100 BPM). No hay que tocar código.

## Bancos

Son **automáticos**: Wwise crea uno por evento. Tras cambiar algo:

1. En Wwise, SoundBank Manager › marca las plataformas › **Generate**.
2. Sube a git los cambios de `GeneratedSoundBanks` junto con los `.wwu`.

Unity no los genera al compilar (`GenerateSoundBanksAsPreBuildStep` está en falso): si se te olvida, la build sale con los sonidos anteriores.

Para lanzar un evento por su nombre desde código, usa `SonidoSuelto.Preparar("Play_X")` y `SonidoSuelto.Sonar("Play_X", posicion)`. Cargar solo el banco no basta: hay que preparar también el evento, y esa clase ya lo hace.

En la **web**, Wwise no lee `StreamingAssets`. La escena `ArranqueWeb` descarga antes los bancos listados en `BancosWeb.txt`, que crea la herramienta de compilar.

## Sonido que no pasa por Wwise

El chat de voz (`ChatVoz`, `VozDeJugador`) usa el audio de Unity.

## Trampas

- Los fundidos de música (`MusicFade`) no se pueden crear por WAAPI: se hacen en Wwise o editando el `.wwu` con el proyecto cerrado.
- Al cambiar el WAV de un segmento de música no cambia su final: borra el segmento y créalo de nuevo.
- Generar un banco por su nombre con WAAPI deja copias sueltas en la raíz de la plataforma. Los buenos son los de `Event/`.
- El puerto 8080 de WAAPI puede chocar con el MCP de Unity. Se cambia en Wwise › User Preferences.
