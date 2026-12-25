# Bitácora

Qué se ha hecho, cuándo y por qué. Lo más nuevo, arriba.

**Cómo ampliarla:** al unir una rama a `dev`, añade tu entrada encima de las demás con el modelo de abajo. Cuenta lo que cambia para quien juega o programa, no la lista de commits. Después ejecuta `python Docs/generar_pdf.py`.

```
## AAAA-MM-DD · Título corto

**Nuevo:** lo que antes no existía.
**Corregido:** qué fallaba y por qué.
**Decidido:** lo que se eligió y el motivo.
**Pendiente:** lo que queda por hacer o probar.
```

## 2026-12-25 · El chat de Twitch juega

| El chat vota | Zombis con el nombre de gente del chat |
|---|---|
| ![Una votación del chat durante la partida](img/twitch-votacion.jpg) | ![Zombis con nombres encima de la barra de vida](img/twitch-nombres.jpg) |

**Nuevo:** quien crea la partida escribe su canal en la sala de espera y su chat participa. No hay que iniciar sesión en Twitch.

- **Votaciones:** el chat elige entre tres cosas, buenas o malas, escribiendo 1, 2 o 3.
- **Zombis con nombre:** algunos llevan el de alguien del chat.
- **Órdenes:** `!horda`, `!niebla`, `!botiquin` y diez más, con espera entre una y otra.
- **Tono** suave, normal o cruel, y cada cosa se puede apagar por separado.
- **Moderación:** `!parar` y `!seguir`. A quien expulsan del chat, su zombi pierde el nombre.

**Cambia:** las barras de vida de los zombis comunes están más bajas, justo encima de la cabeza, y encogen al tenerlos pegados.

**Decidido:** nada de puntos del canal, que obligan a iniciar sesión. Con el chat activo se tapa el código de la partida, para que no salga en el directo; se puede copiar igual.

**Ojo:** Twitch permite leer el chat sin cuenta, pero no lo documenta. Si algún día lo cierra, tocará pedir que se inicie sesión.

**Pendiente:** probarlo en un directo de verdad y en Android.

## 2026-12-25 · Revisión automática en GitHub

**Nuevo:** en cada subida a `dev`, GitHub busca los fallos típicos de trabajar varios en Unity: archivos sin su `.meta`, conflictos a medias, claves publicadas por error, audio fuera de Git LFS o prefabs de red sin registrar. También compila el launcher. [Todo lo que mira](05-builds-y-pruebas.md#comprobaciones-automáticas-en-github).

**Decidido:** no compilar el juego en la nube. Cada vez descargaría 4 GB de Git LFS, que tiene cuota, y habría que guardar allí una licencia de Unity. Hoy no compensa.

## 2026-12-25 · Edificios del Arcade

| Antes | Después |
|---|---|
| ![La comisaría colgando sobre la cuesta](img/edificios-comisaria-antes.jpg) | ![La comisaría apoyada en un zócalo](img/edificios-comisaria-despues.jpg) |
| ![El almacén flotando sobre el suelo](img/edificios-almacen-antes.jpg) | ![El almacén apoyado en el suelo](img/edificios-almacen-despues.jpg) |

**Corregido:** los edificios flotaban, se atravesaban y había paredes invisibles.

- **Flotaban** hasta 1,7 m. Los modelos llevan los cimientos por debajo de la línea del suelo, y el generador los apoyaba encima. Ahora cada edificio dice cuánto se hunde.
- **La comisaría colgaba** sobre la cuesta porque no cabía en lo llano. Ahora es algo más pequeña y tiene zócalo.
- **Se atravesaban:** las plantas altas y los tejados no tenían colisión. En los peores edificios pasaba casi la mitad de los disparos.
- **Paredes invisibles** alrededor de farolas, puestos y vehículos: chocaban como una caja entera. Ahora, con la forma que se ve.

**Nuevo:** «Posuying › Arcade › Comprobar bloques» busca estos fallos en todos los bloques. Hay que pasarlo después de generar.

**Ojo:** al ser sólidos, se puede trepar a los tejados, igual que en Historia. Los zombis normales esperan abajo.

**Coste:** ninguno en FPS. Crear el mapa tarda unas centésimas más.

**Pendiente:** probarlo en la web.

## 2026-12-25 · Niebla nueva en Windows

![Una farola en la bruma, en un mapa Arcade](img/niebla-farola.jpg)

**Corregido:** en la build, la niebla no llegaba a los objetos. Se veían nítidos hasta el final y recortados contra un gris liso: el famoso «muro».

- **Por qué:** Unity solo mete en la build los sombreadores con los tipos de niebla que traen guardados las escenas. En octubre, la herramienta de noche cambió el tipo guardado en `Mapa`, y el que pone el juego en marcha se quedó fuera.
- **Por qué no se vio antes:** el editor los tiene todos, y allí salía bien. Por eso subir la densidad no arreglaba nada.
- Ahora el tipo está fijado en los ajustes del proyecto, y el menú de compilar lo comprueba en cada build. En la web y en Android fallaba lo mismo.

**Nuevo:** bruma volumétrica propia, con bancos y jirones que se mueven, una capa a ras de suelo, rayos de luna entre los edificios y siluetas a contraluz. Por arriba asoman el cielo y la luna.

- La linterna de uno ya no pinta un círculo blanco que tapaba a los enemigos. Las de los compañeros se ven venir.
- Dentro de los edificios hay menos, y por las puertas se ve la de la calle.
- Las barras de vida se pierden en la bruma a la vez que su enemigo.
- El fondo del menú usa la misma bruma, con una farola a contraluz y los colores de la partida.

| Menú antes | Menú después |
|---|---|
| ![Cementerio nítido contra un gris liso](img/niebla-menu-antes.jpg) | ![Cementerio en la bruma, con una farola detrás](img/niebla-menu-despues.jpg) |

**Decidido:** quitar el paquete de bruma que se usaba. Ya estaba en su última versión y no tiene ruido, movimiento ni luz de ambiente, que es lo que da forma a la bruma. La nuestra parte de sus ideas (licencia MIT).

**Coste** (1080p, RTX 3060): 0,8 ms por fotograma en calidad Baja, 1,2 en Media y 1,6 en Alta; la de antes, 0,8. Con 30 enemigos, Historia pasa de 266 a 236 FPS y Arcade sigue en 211.

## 2026-12-25 · Launcher de Windows

![El launcher, con el juego al día](img/launcher.jpg)

**Nuevo:** un programa aparte que instala el juego, lo mantiene al día desde GitHub y lleva la cuenta, la licencia y los gráficos. Solo en Windows: las demás versiones siguen igual.

- El juego puede ir en cualquier disco, y se puede mover después. Si ya hay una copia, se señala su carpeta y no se vuelve a descargar.
- Al actualizar solo baja lo que ha cambiado. Si se corta, sigue donde estaba.
- El juego se abre con la cuenta ya iniciada, así que en su menú no sale la pestaña CUENTA.
- «Posuying › Launcher › Preparar versión» deja listos los archivos para publicar una versión. No sube nada. Pasos en la [guía](09-launcher.md#publicar-una-versión).

**Decidido**

- La licencia se ve y se canjea en el launcher, pero no impide abrir el juego. Qué es gratis y qué no va en el juego y en el servidor, y está por decidir.
- .NET Framework 4.8, que ya viene con Windows: un solo archivo de 0,6 MB y nada más que instalar.

**Pendiente:** publicar la primera versión y probarlo con una cuenta de verdad y en otro PC.

## 2026-12-25 · Cambio de anfitrión

**Corregido:** si el anfitrión salía de una partida Arcade, a los demás se les convertía en Historia y volvían a la sala. Al reconectar, el anfitrión se encontraba eso. En Historia también se perdía la partida.

- **Por qué:** el nuevo anfitrión decidía el modo con lo último elegido en su propio menú. El aviso de «ha cambiado el anfitrión» llegaba un par de segundos tarde.
- **Por qué no se vio antes:** solo se había probado simulándolo en el editor, y por internet el orden es otro.

**Ahora se conserva** el mapa, el nivel, las llaves, las vidas, las puertas, la misión, los enemigos, los objetos, los inventarios, la munición, el marcador y el sitio de cada uno. El corte dura unos 2 s si se sale por el menú y unos 18 s si el juego del anfitrión se cierra de golpe.

**Corregido, de paso**

- Una partida nueva heredaba cosas de la anterior si no se cerraba el juego: vidas gastadas, puertas abiertas, llaves cogidas o la pantalla de derrota.
- Quien estaba en el suelo al cambiar el anfitrión se quedaba de pie e inmortal.
- Los avisos decían que se habían ido jugadores que seguían dentro.

**Nuevo:** prueba automática por internet (`-pruebarelevo`) y, durante el corte, un aviso con la opción de volver al menú.

**Pendiente:** probarlo con la versión web y entre personas.

## 2026-12-22 · Un zombi más en la horda

**Nuevo:** el zombi de la chaqueta (`EnemigoComun`) sale con los comunes, en Historia y en Arcade. Estaba hecho, pero nadie lo usaba.

**Corregido antes de meterlo:** corría a 20 en vez de a 5, habría flotado unos 90 cm y tenía las pieles de otro modelo. Ahora lleva la misma configuración que `EnemigoNormal`.

**Corregido:** la bruma se veía floja en PC. Al dejar de pintarla dos veces (ver la entrada de rendimiento) perdió cuerpo. `densidadVolumen` pasa de 0,5 a 1 y recupera el aspecto de antes, sin volver a pagar la doble pasada. La web no cambia: allí solo hay niebla normal.

## 2026-12-22 · Versiones web y Android, y conexión por internet

**Nuevo**

- El navegador y el PC juegan en la misma partida, y la web elige un servidor cercano por la zona horaria.
- La versión de Android compila con sus sonidos.
- Documentación del proyecto: guías, catálogo de scripts, esta bitácora y su PDF.

**Corregido**

- **La web se veía lisa o en negro.** Al compilar con el editor en otra plataforma se perdían los efectos de pantalla. La herramienta cambia ahora de plataforma antes.
- **Un invitado de PC se caía a los 30 segundos.** La conexión por WebSocket perdía datos al entrar. PC y móvil van por UDP y solo la web usa WebSocket.

**Pendiente:** probar el APK en un teléfono y publicar la web nueva.

## 2026-12-22 · Modo Arcade

![Mapa Arcade generado, visto desde arriba en el editor](img/arcade.jpg)

**Nuevo**

- Segundo modo de juego: tres niveles con mapas generados a partir de 34 bloques. Hay que encontrar las llaves, volver a la salida, aguantar la horda y salir.
- Alijo vigilado, munición y botiquines repartidos, y final propio con «Jugar otra vez».
- Pinos nuevos, con ramas, sin gastar más.

**Decidido:** el mapa se genera dentro de la escena `Mapa` para conservar la sala, el chat y el cambio de anfitrión. Por la red solo viaja un número. No se entra en los edificios.

## 2026-12-22 · Combate, armas y desmembramiento

**Nuevo**

- Los enemigos pierden cabeza, brazos y piernas. Sin una pierna, se arrastran.
- Machete y escopeta recortada, visibles también para los demás jugadores.
- Empujón a los enemigos pegados, heridas de bala y opción para quitar la sangre.
- Munición distinta para cada arma.

**Corregido:** el machete no hacía daño a los enemigos pegados. Ahora los enemigos paran a unos 0,8 m, y a los que están encima se les empuja.

**Decidido**

- Las armas son objetos del inventario, sin excepciones.
- A los enemigos grandes no se les puede empujar.
- El machete sube de 50 a 75 de daño. El Némesis baja de 160 a 120 y el Acechador de 500 a 350. Los comunes suben de 10 a 15.

## 2026-12-22 · Hordas por rachas

**Nuevo:** en Historia hay calma, un aullido de aviso, horda y respiro. Con cada horda llegan uno o dos especiales.

**Antes:** los enemigos llegaban sin parar, sin momentos de tensión ni de descanso.

## 2026-12-22 · HUD, inventario y mando

**Nuevo**

- HUD rehecho con el estilo de los menús.
- Inventario nuevo: arrastrar, dividir montones y ficha de cada objeto. Todo lo valida el servidor.

**Corregido**

- Menús, inventario y pausa se manejan bien con mando.
- En la pantalla de derrota el ratón se quedaba bloqueado.

## 2026-12-22 · Aspecto y rendimiento

![La gasolinera de noche, con el aspecto nuevo](img/noche-humeda.jpg)

**Nuevo**

- Texturas para todo el mapa de Historia, sin mover ninguna pieza.
- Noche húmeda: charcos, suciedad y un filo de luz en enemigos y objetos.

**Corregido**

- **Enemigos invisibles y mallas estiradas.**
- **Un cálculo doble:** la cámara de los brazos repetía la bruma y las sombras de contacto. El fotograma baja de 4,06 a 3,31 ms.
- En segundo plano el juego se limita a 30 FPS.

**Decidido:** texturas y aspecto son provisionales y se quitan desde el menú. Los sustituirán los de nuestro compañero.

| Mapa antes | Mapa después |
|---|---|
| ![Gasolinera con colores lisos](img/mapa-antes.jpg) | ![Gasolinera con texturas](img/mapa-despues.jpg) |

## 2026-12-21 · Enemigos especiales y música adaptativa

**Nuevo**

- Director de especiales: cada uno sale en su tercio del mapa, con sus topes y su ritmo.
- Música que cambia con lo que ocurre: exploración, alerta, combate y peligro. De momento, con pistas libres.

**Pendiente:** las nueve composiciones definitivas.

## 2026-12-05 · Sala de espera y taquilla

![Sala de espera con dos jugadores](img/sala.jpg)

**Nuevo**

- Plató propio para la sala, con pose de reposo para cada jugador.
- Taquilla: cinco trajes y ocho colores, guardados en la cuenta.
- Daño según la zona del cuerpo: cabeza, corazón, torso, extremidades, manos y pies.

**Decidido:** el catálogo de aspecto está pensado para poder cambiar de modelo más adelante.

## 2026-12-04 · Menús y bosque

![Pantalla de título](img/menu.jpg)

**Nuevo**

- Menús rehechos, con el mapa en movimiento de fondo y transiciones.
- Pinar de unos 11.800 árboles alrededor del mapa, que antes acababa en el vacío.

## 2026-11-28 · Licencias y builds que no se mezclan

**Corregido**

- El anfitrión echaba a compañeros con «no tiene el juego». El ticket se perdía al reconectar; ahora se guarda y dura 30 minutos.
- La web servía versiones antiguas guardadas en caché.
- Partidas con builds distintas: ahora se rechaza a quien tenga otro código.

**Decidido:** los tickets no usan ninguna clave secreta, porque el repositorio es público.

## 2026-11-18 · Cuentas y sonido en todas las plataformas

**Nuevo**

- Cuentas con usuario y contraseña, y licencias con códigos de un solo uso.
- Wwise suena también en Android y en el navegador.

## 2026-10-17 · Multiplataforma

**Nuevo**

- Primeras versiones para Android y navegador, con controles táctiles.
- Publicación de la web en Vercel.

## 2026-10-09 · Bruma volumétrica

**Nuevo:** bruma espesa, con calidad y densidad en las opciones.

**Corregido:** se veía la barra de vida de algunos enemigos, pero no el cuerpo. Sus huesos no se movían si nacían fuera de la vista.

## 2026-10-04 · Sala de espera

**Nuevo:** antes de jugar se pasa por una sala donde cada uno marca LISTO, y el anfitrión acepta a quien llega tarde.

## 2026-10-02 · La misión

**Nuevo**

- Misión de la bomba: recogerla, colocarla y escapar antes de que explote.
- Puertas, portones, llaves y tarjetas de acceso.
- Chat de texto, chat de voz por cercanía y marcadores para el equipo.
- Sonidos de disparo con Wwise y dispersión según el movimiento.

## 2026-09-30 · Final y objetos que sueltan los enemigos

**Nuevo**

- Los enemigos sueltan munición y botiquines, y al caer se deja una mochila.
- Se reaparece en el tercio al que ha llegado el equipo.
- Escena final con vídeo.

## 2026-09-25 · Mapa definitivo y Wwise

**Nuevo**

- `Mapa.unity`, el mapa de Historia hecho a mano, dividido en tres tercios.
- Primera integración de Wwise.

## 2026-09-16 · Orden en el proyecto

**Decidido:** todo lo nuestro va en `Assets/_Posuying`, ordenado por función, y lo externo en `Assets/Terceros`.

**Nuevo:** música de menú y control de volumen.

## 2026-09-07 · Los enemigos especiales

**Nuevo**

- Los ocho especiales: Acechador, Garrador, Némesis, Cobarde, Tanque, Hunter, Psycho-Killer y Alertador.
- Sistemas que comparten: ruido, visión, escondites y avisos entre ellos.

**Corregido (9 y 10 de septiembre):** andaban a tirones porque repetían una ruta imposible.

## 2026-08-31 · Compañeros, muerte con física y modelos propios

**Nuevo**

- Nombres sobre la cabeza, minimapa y supervivientes controlados por la máquina.
- Muerte de enemigos con ragdoll.
- Edificios, vehículos y objetos de ambientación hechos en Blender.

**Corregido:** al cerrar el juego de golpe quedaban partidas fantasma que impedían volver a entrar.

## 2026-08-29 · Caer y levantarse

**Nuevo**

- Estado de abatido, reanimación entre compañeros y vidas de equipo.
- Partidas con contraseña.

## 2026-08-05 · Armas y animaciones

**Nuevo**

- Apuntado y disparo.
- Durante el resto del mes, animaciones de movimiento, salto y armas a dos manos.

## 2026-08-01 · Multijugador

**Nuevo**

- Partidas por internet con código, sin abrir puertos.
- Inventario, menú principal y avisos en pantalla.
- Cambio de anfitrión sin perder la partida (2 de agosto).

## 2026-07-14 · Supervivencia básica

**Nuevo:** correr, agacharse, trepar, aguante, linterna con batería y el primer director de hordas.

## 2026-06-13 · Empieza el proyecto

**Nuevo:** repositorio, personaje en primera persona, cuatro tipos de enemigo y sistema de vida.
