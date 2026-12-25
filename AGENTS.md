# Guía para asistentes de IA

Lee esto antes de tocar nada. El detalle está en [Docs](README.md#documentación).

## Qué es

Terror cooperativo online en primera persona. Unity 6000.0.44f1, URP 17 (Forward+), Netcode for GameObjects 2.13.1,
Unity Transport, Relay y Lobby (paquete Multiplayer Services 2.3.0), Wwise 2025.1.11, Cloud Code y Cloud Save.
El código, los comentarios y la interfaz están en español.

## Dónde mirar

| Necesitas | Ve a |
|---|---|
| Qué hace un script | [Docs/catalogo-scripts.md](Docs/catalogo-scripts.md) |
| Cómo encajan los sistemas | [Docs/01-codigo.md](Docs/01-codigo.md) |
| Pasos para añadir contenido | [Docs/06-recetas.md](Docs/06-recetas.md) |
| Qué se hizo y por qué | [Docs/bitacora.md](Docs/bitacora.md) |
| El launcher de Windows y cómo publicar | [Docs/09-launcher.md](Docs/09-launcher.md) |
| Un fallo raro | [Docs/07-trampas.md](Docs/07-trampas.md), antes de investigar de cero |

## Reglas

1. **Manda el servidor.** Vida, inventario, enemigos, puertas y misiones los decide el anfitrión. Un cliente pide con un RPC y el servidor valida.
2. **Todo objeto de red que se cree en partida** tiene que estar en `Assets/DefaultNetworkPrefabs.asset`, con la raíz del prefab activa.
3. **Si añades estado a la partida**, tiene que sobrevivir al cambio de anfitrión y ponerse a cero en una partida nueva: `OnlineSession.SigueLaPartida` dice cuál de las dos es. Lo que se crea en partida va en `Red/WorldState.cs` y `Red/WorldRestorer.cs`, y sube `WorldState.Version`. Ver la [receta](Docs/06-recetas.md#añadir-algo-que-sobreviva-al-cambio-de-anfitrión).
4. **Pregunta por acciones, no por teclas:** `Controles.Pulsado(Accion.X)`. Así funcionan teclado, mando y pantalla táctil.
5. **Pregunta por capacidades, no por plataformas:** `Plataforma.EsWeb`, `Plataforma.Tactil`, `Plataforma.HayMicrofono`...
6. **No edites scripts con el editor en Play:** la recompilación rompe la partida en marcha.
7. **No edites archivos del proyecto mientras se compila una build.**
8. **El mapa de Historia está hecho a mano.** No muevas ni regeneres nada de él; solo materiales, y con su herramienta.
9. **No toques sin hablarlo:** `Nucleo/RagdollDeath.cs` (muerte con física) y `Escenas/TestShader` (shader de prueba). Son de otros compañeros.
10. **Los enemigos grandes no se empujan** (Tanque, Garrador, Acechador, Némesis). Es una decisión de diseño: `SePuedeEmpujar = false`.
11. **Repositorio público:** sin secretos en código, documentos ni Cloud Code. Recursos nuevos, preferiblemente CC0, y apuntados con su origen.
12. **No cambies el modo de serialización del proyecto.**

## Antes de dar algo por hecho

- Compila sin errores en Unity.
- Si toca la red, pruébalo con **dos copias**, y por internet además de en local: hay fallos que solo salen con Relay. Ver [Builds y pruebas](Docs/05-builds-y-pruebas.md).
- Si toca el rendimiento, mídelo **en una build**, no en el editor.
- Cambiar el valor por defecto de un campo público **no** cambia los prefabs ni escenas que ya lo tienen guardado.
- Si cambias las opciones gráficas de `GameSettings`, cámbialas también en `Launcher/Nucleo/Graficos.cs`.
- Si añades un script, ponle un comentario de cabecera y ejecuta `python Docs/generar_catalogo.py`.

## Git

- `main` es la rama estable, `dev` la de trabajo. Cada tarea, en una rama nueva desde `dev`.
- Al unir una rama a `dev`, añade tu entrada arriba del todo en `Docs/bitacora.md` y ejecuta `python Docs/generar_pdf.py`.
- Antes de subir: `python .github/revisar.py` (8 s, sobre lo que ya tenga `git add`). GitHub lo repite en cada subida a `dev`.
- Audio, FBX, PNG, EXR, TIF y MP4 van por Git LFS, que tiene cuota: música en estéreo a 32 kHz y como mucho 90 s.
- Tras compilar, Unity puede marcar como cambiados algunos `.meta` de `Assets/Wwise/API/Runtime/Plugins`. No los subas.
