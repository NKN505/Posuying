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

## Falta probar

- El APK en un **teléfono**.
- Con **personas** jugando, y con más de dos jugadores.
- El cambio de anfitrión con la versión **web**, y entre cuentas con licencia (se ha probado con builds de desarrollo).
- Un **mando** físico (se ha probado con uno simulado).
- Un PC **modesto**.

## Falta hacer

- Publicar la web nueva en Vercel.
- La mecánica del poseído (un jugador impostor), sin empezar.
- Compras en Steam, App Store y tienda propia. La base de cuentas y licencias ya está.
- **Niebla de Windows:** averiguar por qué se ve como un muro gris en la lejanía, y no volumétrica ni realista, y arreglarlo.
- **Launcher para Windows:** estudiar cómo hacerlo. Llevaría la cuenta, la licencia y quizá unas primeras opciones gráficas. Las demás versiones (web, Android...) siguen como ahora, con todo dentro del juego.
- **A futuro:** integrar el juego con Twitch. Falta decidir qué haría.

## Limpieza pendiente

Restos que no usa el juego: `Scripts/Armas/Weapon-1.cs`, `Scripts/Debug/TestAnim.cs`, `Puertas/Comportamiento/KeyData.cs`, `Otros/RuiCamera.cs`, `Escenas/Map.unity`, `Escenas/test.unity` y, en la raíz, `kinc.dmp` y `logRunSetup.txt`.
