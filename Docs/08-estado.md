# Estado a 25 de diciembre de 2026

## Provisional

| Qué | Lo sustituirá |
|---|---|
| Música: 12 pistas CC0 | Las 9 composiciones propias |
| Sonidos del machete, la escopeta, la sangre y el aviso de horda (CC0) | Si se quieren propios |
| Texturas del mapa de Historia | Las de nuestro compañero |
| Shader y aspecto visual | El shader de nuestro compañero |
| Reparto de especiales por tercios | Los niveles finales |
| Accesorios del personaje | El sistema está hecho; faltan modelos |

## Probado

- Historia y Arcade enteros con dos copias en el mismo PC, sin errores.
- Por internet: PC con PC y web con PC, más de un minuto en la sala y en partida.
- Por internet, que el **anfitrión se vaya** y vuelva, en Historia y en Arcade, con dos y tres copias.
- La web se ve bien y carga sus sonidos sin errores en el navegador. El APK de Android compila con sus sonidos dentro.
- La **niebla nueva**, en una build de Windows (menú, sala, Historia y Arcade, con las cuatro calidades) y en el menú de la web, que lleva la normal y ahora sí llega a los objetos.
- Los **edificios del Arcade**: los 34 bloques y 120 mapas con la comprobación automática, y una partida entera con dos copias de la build.
- **Twitch**: Historia y Arcade con dos copias y un chat inventado, el cambio de anfitrión por internet, y la lectura de un canal real en Windows y en el navegador.
- El **launcher**, contra un servidor de pruebas: instalar, actualizar, cortes de conexión, archivos dañados, mover de disco, renovarse, desinstalar, y abrir la build de verdad con la sesión iniciada.

## Falta probar

- El APK en un **teléfono**.
- Con **personas** jugando, y con más de dos jugadores.
- El cambio de anfitrión con la versión **web**, y entre cuentas con licencia (se ha probado con builds de desarrollo).
- Un **mando** físico (se ha probado con uno simulado).
- Un PC **modesto**.
- La niebla nueva en **Android**, y una partida entera en la **web** con ella.
- El Arcade en la **web** con los edificios nuevos: sus colisiones se calculan al crear el mapa, y en el navegador puede tardar más.
- Twitch en un **directo de verdad**, con gente votando, y en Android.
- El launcher con una **cuenta de verdad**, en otro PC y bajando de GitHub (aún no hay ninguna versión publicada).

## Falta hacer

- **Publicar la primera versión** para el launcher ([pasos](09-launcher.md#publicar-una-versión)).
- **Decidir qué incluye la licencia.** La idea: gratis los primeros mapas de Historia; con licencia, todos los mapas, el Arcade y aspectos exclusivos. Hoy hace falta para jugar online.
- **Límite de espera al entrar en una partida.** Hoy, si Unity no contesta, el jugador se queda esperando para siempre ([detalle](07-trampas.md#red)).
- Publicar la web nueva en Vercel.
- La mecánica del poseído (un jugador impostor), sin empezar.
- Compras en Steam, App Store y tienda propia. La base de cuentas y licencias ya está.
- **A futuro:** iconos propios (ventana, `.exe`, móvil y web) y quitar el «Made with Unity» del arranque.

## Limpieza pendiente

Restos que no usa el juego: `Scripts/Armas/Weapon-1.cs`, `Scripts/Debug/TestAnim.cs`, `Puertas/Comportamiento/KeyData.cs`, `Otros/RuiCamera.cs`, `Escenas/Map.unity`, `Escenas/test.unity` y, en la raíz, `kinc.dmp` y `logRunSetup.txt`.
