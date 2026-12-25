# Catálogo de scripts

Generado con `python Docs/generar_catalogo.py`: no lo edites a mano. El texto sale del comentario de cabecera de cada script.

## Puertas/Comportamiento

| Script | Qué hace |
|---|---|
| [Door.cs](../Assets/_Posuying/Puertas/Comportamiento/Door.cs) | Puerta simple o doble: se abre sola al acercarse un jugador y, si esta cerrada, solo a quien lleve su llave. |
| [Key.cs](../Assets/_Posuying/Puertas/Comportamiento/Key.cs) | Llave que se recoge del mundo. |
| [KeyData.cs](../Assets/_Posuying/Puertas/Comportamiento/KeyData.cs) | Ya no se usa (las llaves son Key.cs). Se puede borrar. |
| [MensajePantalla.cs](../Assets/_Posuying/Puertas/Comportamiento/MensajePantalla.cs) | Mensaje grande en el centro de la pantalla que se desvanece solo. |
| [PuertaTarjeta.cs](../Assets/_Posuying/Puertas/Comportamiento/PuertaTarjeta.cs) | Porton que se abre con la tarjeta de su color, solo desde un lado, y se queda abierto. |
| [Tarjeta.cs](../Assets/_Posuying/Puertas/Comportamiento/Tarjeta.cs) | Tarjeta de acceso que se recoge del mundo. |

## Puertas/Editor

| Script | Qué hace |
|---|---|
| [AnadirDoorAPuertas.cs](../Assets/_Posuying/Puertas/Editor/AnadirDoorAPuertas.cs) | Posuying > Puertas > Añadir Door a todas las puertas Busca en la escena abierta cada puerta (el objeto "Puerta..." que contiene alguna "Hoja") y le añade Door y NetworkObject si no los tiene. No toca los prefabs ni guarda la escena. |
| [MontarPortonTarjeta.cs](../Assets/_Posuying/Puertas/Editor/MontarPortonTarjeta.cs) | Posuying > Puertas > Montar portón con tarjeta (muro / ROJA 3er tercio) Crea el objeto del portón con PuertaTarjeta usando las dos hojas como piezas móviles, y coloca su tarjeta delante, en el lado desde el que se abre. No toca prefabs ni guarda la escena. |
| [RecolocarPuertas1erTercio.cs](../Assets/_Posuying/Puertas/Editor/RecolocarPuertas1erTercio.cs) | Devuelve las 30 puertas del primer tercio a sus posiciones guardadas (menu Posuying > Puertas). |
| [RestaurarPuertas1erTercio.cs](../Assets/_Posuying/Puertas/Editor/RestaurarPuertas1erTercio.cs) | Escribe en Temp un JSON con el estado de las puertas del primer tercio. Solo lee. |

## Scripts/Ajustes

| Script | Qué hace |
|---|---|
| [Controles.cs](../Assets/_Posuying/Scripts/Ajustes/Controles.cs) | Controles configurables, para teclado y raton Y para mando. |
| [ControlesTactiles.cs](../Assets/_Posuying/Scripts/Ajustes/ControlesTactiles.cs) | Controles en pantalla para movil (y para un navegador de movil). |
| [GameSettings.cs](../Assets/_Posuying/Scripts/Ajustes/GameSettings.cs) | Todos los ajustes del juego, guardados en el equipo y aplicados al arrancar. |
| [Plataforma.cs](../Assets/_Posuying/Scripts/Ajustes/Plataforma.cs) | En que esta corriendo el juego y que puede hacer ahi. El resto del codigo pregunta aqui en vez de mirar la plataforma directamente |

## Scripts/Arcade

| Script | Qué hace |
|---|---|
| [BloqueArcade.cs](../Assets/_Posuying/Scripts/Arcade/BloqueArcade.cs) | Un bloque del modo Arcade: una parcela ya montada (edificios y objetos) que el generador coloca y gira por el mapa. Los crea Posuying > Arcade > Generar bloques (Editor/GenerarBloquesArcade.cs), que tambien calcula las listas de abajo. |
| [MapaArcade.cs](../Assets/_Posuying/Scripts/Arcade/MapaArcade.cs) | Construye en la escena el mapa que describe un PlanoArcade: suelo, bloques, vegetacion, puntos de aparicion y, en el servidor, las rutas de los enemigos. |
| [ModoArcade.cs](../Assets/_Posuying/Scripts/Arcade/ModoArcade.cs) | Modo Arcade: mapas generados. Lleva la partida entera de ese modo: 1. Buscar 2 o 3 llaves repartidas por el mapa. 2. Volver a la salida y abrirla: hay que aguantar una horda. 3. Salir todos juntos. |
| [PaletaArcade.cs](../Assets/_Posuying/Scripts/Arcade/PaletaArcade.cs) | Todo lo que necesita el modo Arcade para montar un mapa. Lo crea el menu Posuying > Arcade. Va en Resources para entrar en las builds. |
| [PlanoArcade.cs](../Assets/_Posuying/Scripts/Arcade/PlanoArcade.cs) | El plano de un mapa Arcade: solo numeros, sin crear nada en la escena. Con la misma semilla y el mismo nivel sale identico en todas las maquinas, asi que por la red solo viaja la semilla. |

## Scripts/Armas

| Script | Qué hace |
|---|---|
| [ArmaDeFuego.cs](../Assets/_Posuying/Scripts/Armas/ArmaDeFuego.cs) | Lo comun a las armas de fuego (pistola, escopeta...): leer los botones de disparar y recargar, el fogonazo, la luz y los sonidos con sala. Cada arma pone sus numeros y su Fire(). |
| [BulletTracer.cs](../Assets/_Posuying/Scripts/Armas/BulletTracer.cs) | Estela visual de un disparo. Va del canon al punto de impacto y se adelgaza hasta desaparecer. No tiene ninguna logica de juego: es solo presentacion. |
| [Escopeta.cs](../Assets/_Posuying/Scripts/Armas/Escopeta.cs) | Escopeta recortada de dos canones. |
| [Handgun.cs](../Assets/_Posuying/Scripts/Armas/Handgun.cs) | La pistola. Lo que comparte con las demas armas de fuego (botones, fogonazo, sonidos) esta en ArmaDeFuego. |
| [Weapon-1.cs](../Assets/_Posuying/Scripts/Armas/Weapon-1.cs) | Archivo duplicado vacio. Se puede borrar. |
| [Weapon.cs](../Assets/_Posuying/Scripts/Armas/Weapon.cs) | Clase base de todas las armas: cargador, municion de reserva, cadencia, dano por zonas y como se sostiene (WeaponGrip). |
| [WeaponIKTargets.cs](../Assets/_Posuying/Scripts/Armas/WeaponIKTargets.cs) | Marca en un arma donde tienen que agarrarla las manos. |

## Scripts/Audio

| Script | Qué hace |
|---|---|
| [AjustesMusica.cs](../Assets/_Posuying/Scripts/Audio/AjustesMusica.cs) | Ajustes de la musica adaptativa (MusicaAdaptativa). Vive en Resources/Musica/AjustesMusica; si no existe se usan estos valores. |
| [BancosWeb.cs](../Assets/_Posuying/Scripts/Audio/BancosWeb.cs) | Pantalla de arranque de la version web: deja los bancos de sonido de Wwise donde Wwise los busca y despues abre el juego. |
| [ChatVoz.cs](../Assets/_Posuying/Scripts/Audio/ChatVoz.cs) | Chat de voz de proximidad, pulsando una tecla para hablar. |
| [MusicaAdaptativa.cs](../Assets/_Posuying/Scripts/Audio/MusicaAdaptativa.cs) | Musica adaptativa (documento "Adaptive OST"): 9 composiciones, una por identidad (Urbano, Pueblo, Militar) y lugar (Calle, Interior, Especial), cada una con 4 secciones: Exploracion, Alerta, Combate y Peligro. |
| [SonidoGolpe.cs](../Assets/_Posuying/Scripts/Audio/SonidoGolpe.cs) | Sonidos del cuerpo a cuerpo (Wwise, carpeta Gore): el silbido del machete al lanzarlo y, cuando llega, el tajo en la carne con la sangre que salpica, o el empujon. Cada evento elige una variante al azar, asi que casi nunca suenan dos golpes iguales. |
| [SonidoSuelto.cs](../Assets/_Posuying/Scripts/Audio/SonidoSuelto.cs) | Un sonido de Wwise que no pertenece a ningun objeto (un corte, un golpe): suena en un punto y se olvida. Los bancos son automaticos, uno por evento: la primera vez hay que cargarlo, y por eso conviene llamar antes a Preparar y que el primer golpe no tire. |
| [VozDeJugador.cs](../Assets/_Posuying/Scripts/Audio/VozDeJugador.cs) | La voz de UN jugador sonando en el mundo. Lo crea ChatVoz sobre el jugador que habla la primera vez que llega audio suyo. |
| [WwiseRoomAcoustics.cs](../Assets/_Posuying/Scripts/Audio/WwiseRoomAcoustics.cs) | Acustica de interiores: decide si un punto esta fuera o en una sala pequena, mediana o grande y lo manda al Aux Bus de Wwise. |
| [ZonaMusical.cs](../Assets/_Posuying/Scripts/Audio/ZonaMusical.cs) | Caja que fuerza la musica de una zona: un interior ESPECIAL (la estacion de comunicaciones...) y/o otra identidad (Urbano, Pueblo, Militar). |

## Scripts/Debug

| Script | Qué hace |
|---|---|
| [TestAnim.cs](../Assets/_Posuying/Scripts/Debug/TestAnim.cs) | Prueba antigua de animaciones. No se usa. |

## Scripts/Depuracion

| Script | Qué hace |
|---|---|
| [FotosBruma.cs](../Assets/_Posuying/Scripts/Depuracion/FotosBruma.cs) | Fotos de la bruma, siempre desde los mismos sitios, para comparar un antes y un despues. NO hace nada en una partida normal: solo con "-fotosbruma ". |
| [MedirHorda.cs](../Assets/_Posuying/Scripts/Depuracion/MedirHorda.cs) | Cuanto cuesta la horda, con los enemigos vivos y atacando. NO hace nada en una partida normal: solo con "-medirhorda " (junto con -autohost). Con "-arcade" se mide en un mapa generado en vez de en Historia. |
| [MedirRendimiento.cs](../Assets/_Posuying/Scripts/Depuracion/MedirRendimiento.cs) | Cuanto cuesta cada efecto, en milisegundos de grafica. NO hace nada en una partida normal: solo si el juego se arranca con "-medir " (junto con -autohost). |
| [PruebaArcade.cs](../Assets/_Posuying/Scripts/Depuracion/PruebaArcade.cs) | Prueba automatica del Arcade con dos copias del juego. NO hace nada en una partida normal: solo con el argumento -pruebaarcade , junto a los de SondaPruebas |
| [PruebaHistoria.cs](../Assets/_Posuying/Scripts/Depuracion/PruebaHistoria.cs) | Prueba automatica de la Historia con dos copias del juego. NO hace nada en una partida normal: solo con el argumento -pruebahistoria , junto a los de SondaPruebas |
| [PruebaRelevo.cs](../Assets/_Posuying/Scripts/Depuracion/PruebaRelevo.cs) | Prueba automatica del cambio de anfitrion, por internet y con dos o mas copias del juego. NO hace nada en una partida normal: solo con el argumento -pruebarelevo y una carpeta. |
| [PruebaTwitch.cs](../Assets/_Posuying/Scripts/Depuracion/PruebaTwitch.cs) | Prueba automatica del modo Twitch. NO hace nada en una partida normal: solo con uno de estos argumentos, junto a los de SondaPruebas |
| [SondaPruebas.cs](../Assets/_Posuying/Scripts/Depuracion/SondaPruebas.cs) | Herramienta de pruebas de red. NO hace nada en una partida normal: solo se activa si el juego se arranca con argumentos en la linea de comandos. |

## Scripts/Editor

| Script | Qué hace |
|---|---|
| [ColocarEdificios.cs](../Assets/_Posuying/Scripts/Editor/ColocarEdificios.cs) | Coloca los edificios modelados en Blender sobre el greybox de TestMap. |
| [ComprobarArcade.cs](../Assets/_Posuying/Scripts/Editor/ComprobarArcade.cs) | Repasa los bloques del Arcade como lo haria un jugador: que nada flote, que lo que se ve se pueda tocar y que no haya paredes invisibles. Pasarlo despues de "Generar todo". |
| [GenerarArboles.cs](../Assets/_Posuying/Scripts/Editor/GenerarArboles.cs) | Posuying > Entorno > Generar arboles |
| [GenerarArcade.cs](../Assets/_Posuying/Scripts/Editor/GenerarArcade.cs) | Monta todo lo del modo Arcade a partir de lo que ya hay en el proyecto: - materiales con textura (Arte/Arcade/Texturas, CC0 de ambientCG), - plantas, - los BLOQUES |
| [GenerarBosque.cs](../Assets/_Posuying/Scripts/Editor/GenerarBosque.cs) | Posuying > Entorno > Generar bosque |
| [GenerarCatalogoAspecto.cs](../Assets/_Posuying/Scripts/Editor/GenerarCatalogoAspecto.cs) | Posuying > Personaje > Generar catalogo de aspecto |
| [GenerarPlato.cs](../Assets/_Posuying/Scripts/Editor/GenerarPlato.cs) | Posuying > Sala > Generar plato |
| [HuellaBuild.cs](../Assets/_Posuying/Scripts/Editor/HuellaBuild.cs) | Antes de cada build (por el menu Posuying o por File > Build) apunta en Resources/HuellaBuild.txt una huella del codigo del juego. |
| [IluminacionNoche.cs](../Assets/_Posuying/Scripts/Editor/IluminacionNoche.cs) | Posuying > Iluminación > Noche con luna (escena abierta) |
| [MaterialesJugador.cs](../Assets/_Posuying/Scripts/Editor/MaterialesJugador.cs) | Posuying > Jugador > Poner texturas al jugador (Military) |
| [MenuAspecto.cs](../Assets/_Posuying/Scripts/Editor/MenuAspecto.cs) | Posuying > Aspecto: enciende y apaga el aspecto provisional (AspectoVisual.cs). Tambien ajusta las sombras de contacto (SSAO) de PC_Renderer, que no se pueden cambiar desde un Volume. |
| [MontarDirectorEspeciales.cs](../Assets/_Posuying/Scripts/Editor/MontarDirectorEspeciales.cs) | Posuying > Enemigos > Montar director de especiales |
| [MontarEscopeta.cs](../Assets/_Posuying/Scripts/Editor/MontarEscopeta.cs) | Posuying > Armas > Montar escopeta |
| [MontarGore.cs](../Assets/_Posuying/Scripts/Editor/MontarGore.cs) | Posuying > Gore > Montar recursos |
| [MontarTeletransporte.cs](../Assets/_Posuying/Scripts/Editor/MontarTeletransporte.cs) | Posuying > Partida > Montar teletransporte (telecomunicaciones > 3er tercio) |
| [MontarTwitch.cs](../Assets/_Posuying/Scripts/Editor/MontarTwitch.cs) | Posuying > Partida > Montar Twitch |
| [Multiplataforma.cs](../Assets/_Posuying/Scripts/Editor/Multiplataforma.cs) | Posuying > Multiplataforma |
| [MusicaImportSettings.cs](../Assets/_Posuying/Scripts/Editor/MusicaImportSettings.cs) | Ajustes de importacion para la musica: cualquier audio que se meta en una carpeta "Musica" se importa en streaming y comprimido. |
| [NKNAlinearClips.cs](../Assets/_Posuying/Scripts/Editor/NKNAlinearClips.cs) | Alinea los clips humanoides del jugador con el forward de la camara. |
| [NKNAnimatorBuilder.cs](../Assets/_Posuying/Scripts/Editor/NKNAnimatorBuilder.cs) | Construye el Animator Controller del jugador y los Override Controllers por tipo de arma, sin tocar nada a mano. |
| [PrepararLauncher.cs](../Assets/_Posuying/Scripts/Editor/PrepararLauncher.cs) | Deja lista una version de Windows para publicarla (menu Posuying > Launcher > Preparar version): hace la build, compila el launcher y lo reparte todo en los archivos que hay que subir a GitHub. |
| [PublicarWeb.cs](../Assets/_Posuying/Scripts/Editor/PublicarWeb.cs) | Posuying > Multiplataforma > Publicar web en Vercel |
| [SondaLocomocion.cs](../Assets/_Posuying/Scripts/Editor/SondaLocomocion.cs) | HERRAMIENTA DE DIAGNOSTICO, TEMPORAL. Solo editor, no entra en la build. |
| [TexturizarHistoria.cs](../Assets/_Posuying/Scripts/Editor/TexturizarHistoria.cs) | Texturas del mapa de Historia. PROVISIONAL: se cambiaran por las propias. |

## Scripts/Enemigos/Base

| Script | Qué hace |
|---|---|
| [EnemyBehaviour.cs](../Assets/_Posuying/Scripts/Enemigos/Base/EnemyBehaviour.cs) | Clase base de TODOS los enemigos: objetivo mas cercano, persecucion por NavMesh, rutas imposibles, dano, empujon, aturdimiento y muerte. |
| [EnemyHealthBar.cs](../Assets/_Posuying/Scripts/Enemigos/Base/EnemyHealthBar.cs) | Barra de vida sobre la cabeza del enemigo, siempre girada hacia la camara. |
| [EnemyLocomotionAnimator.cs](../Assets/_Posuying/Scripts/Enemigos/Base/EnemyLocomotionAnimator.cs) | Pone la animación de andar/correr a cualquier enemigo, sin que su script de IA tenga que saber nada de animación. |
| [EnemyRangedAttack.cs](../Assets/_Posuying/Scripts/Enemigos/Base/EnemyRangedAttack.cs) | Ataque a distancia para enemigos. Lo usan el Cobarde (segundo tercio) y, más adelante, el Hunter y el Psycho-Killer del tercero. |
| [SkinAleatoria.cs](../Assets/_Posuying/Scripts/Enemigos/Base/SkinAleatoria.cs) | Da a cada personaje un aspecto aleatorio al aparecer. |
| [SueltaAlMorir.cs](../Assets/_Posuying/Scripts/Enemigos/Base/SueltaAlMorir.cs) | Al morir, el enemigo puede dejar municion o un botiquin en el suelo. |
| [Tambaleo.cs](../Assets/_Posuying/Scripts/Enemigos/Base/Tambaleo.cs) | El cuerpo de un enemigo se vence hacia atras al recibir un empujon y vuelve. |
| [ZonasCuerpo.cs](../Assets/_Posuying/Scripts/Enemigos/Base/ZonasCuerpo.cs) | Dano por localizacion: sabe que parte del cuerpo cruza un disparo (cabeza, corazon, torso, extremidades, manos y pies) y su multiplicador. |

## Scripts/Enemigos/Complejos

| Script | Qué hace |
|---|---|
| [CowardEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Complejos/CowardEnemy.cs) | "El Cobarde" (enemigo 5 de la especificación, segundo tercio). |
| [HunterEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Complejos/HunterEnemy.cs) | "El Hunter" (enemigo 7 de la especificación, tercer tercio, común). |
| [NemesisEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Complejos/NemesisEnemy.cs) | "El Nemesis" (enemigo 3 de la especificación, primer tercio, raro). |
| [PsychoKillerEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Complejos/PsychoKillerEnemy.cs) | "El Psycho-Killer" (enemigo 8 de la especificación, tercer tercio, semicomún). |
| [SoundHunterEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Complejos/SoundHunterEnemy.cs) | "El Garrador" (enemigo 2 de la especificación, primer tercio). |
| [SpotterEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Complejos/SpotterEnemy.cs) | "El Alertador" (enemigo 9 de la especificación, tercer tercio, raro). |
| [StalkerEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Complejos/StalkerEnemy.cs) | El Acechador: avanza hacia ti mientras nadie lo mira y se queda petrificado en el instante en que entra en el campo de visión de alguien. |
| [TankEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Complejos/TankEnemy.cs) | "El Tanque" (enemigo 6 de la especificación, segundo tercio, raro). |

## Scripts/Enemigos/Horda

| Script | Qué hace |
|---|---|
| [DirectorEspeciales.cs](../Assets/_Posuying/Scripts/Enemigos/Horda/DirectorEspeciales.cs) | Director de los enemigos ESPECIALES (Acechador, Garrador, Nemesis, Cobarde, Tanque, Hunter, PsychoKiller, Alertador), aparte de la horda. |
| [EnemySpawnPoint.cs](../Assets/_Posuying/Scripts/Enemigos/Horda/EnemySpawnPoint.cs) | Punto donde pueden aparecer enemigos: lejos, fuera de la vista de todos y con ruta hasta un jugador. |
| [FastEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Horda/FastEnemy.cs) | Comun rapido de la horda. |
| [HoppingEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Horda/HoppingEnemy.cs) | Comun saltarin: avanza a saltos moviendose el mismo (el NavMeshAgent solo calcula la ruta). |
| [HordeDirector.cs](../Assets/_Posuying/Scripts/Enemigos/Horda/HordeDirector.cs) | Director de hordas estilo Left4Dead. |
| [NormalEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Horda/NormalEnemy.cs) | Comun normal de la horda. Lo usan EnemigoNormal y EnemigoComun. |
| [RitmoHordas.cs](../Assets/_Posuying/Scripts/Enemigos/Horda/RitmoHordas.cs) | Fases de la horda en Historia (calma, aviso, horda y respiro) y todos sus numeros. Se ajusta en HordeDirector > Ritmo. |
| [SlowEnemy.cs](../Assets/_Posuying/Scripts/Enemigos/Horda/SlowEnemy.cs) | Comun lento de la horda. |

## Scripts/Entorno

| Script | Qué hace |
|---|---|
| [AjusteLuzBruma.cs](../Assets/_Posuying/Scripts/Entorno/AjusteLuzBruma.cs) | Cuanto se ve el haz de ESTA luz en la bruma volumetrica (Bruma le pone a cada luz el mismo brillo en el aire; con esto se le sube o se le baja a una). |
| [AjustesAspecto.cs](../Assets/_Posuying/Scripts/Entorno/AjustesAspecto.cs) | Los valores del aspecto del juego (ver AspectoVisual.cs). Se tocan en el Inspector: Assets/_Posuying/Resources/Aspecto/AjustesAspecto. Se ven al momento, tambien jugando. |
| [AjustesBruma.cs](../Assets/_Posuying/Scripts/Entorno/AjustesBruma.cs) | Los valores de la bruma (ver Bruma.cs). Es un asset para poder tocarlos desde el Inspector sin abrir la escena: Assets/_Posuying/Resources/Bruma/AjustesBruma. Los cambios se ven al momento, tambien con el juego en marcha. |
| [ArbolesDatos.cs](../Assets/_Posuying/Scripts/Entorno/ArbolesDatos.cs) | Los arboles del bosque: varios distintos de cada tipo, hechos por codigo con el menu Posuying > Entorno > Generar arboles (Editor/GenerarArboles.cs). Los dibuja Bosque.cs, tanto en el pinar de Historia como en los mapas del modo Arcade. |
| [AspectoPersonajes.cs](../Assets/_Posuying/Scripts/Entorno/AspectoPersonajes.cs) | Aspecto PROVISIONAL de lo que no es el mapa: enemigos, jugadores, armas y objetos. |
| [AspectoVisual.cs](../Assets/_Posuying/Scripts/Entorno/AspectoVisual.cs) | Aspecto PROVISIONAL del juego: noche fria y humeda. |
| [Bosque.cs](../Assets/_Posuying/Scripts/Entorno/Bosque.cs) | Pinar alrededor del mapa: que el mundo no se acabe en el borde jugable. |
| [BosqueDatos.cs](../Assets/_Posuying/Scripts/Entorno/BosqueDatos.cs) | Datos del bosque que rodea el mapa: los genera el menu Posuying > Entorno > Generar bosque (Editor/GenerarBosque.cs) y los dibuja Bosque.cs al jugar. |
| [Bruma.cs](../Assets/_Posuying/Scripts/Entorno/Bruma.cs) | Bruma espesa y volumetrica, al estilo del primer Silent Hill: a unas decenas de metros todo se pierde en un gris azulado y los enemigos salen de la nada. |
| [BrumaVolumen.cs](../Assets/_Posuying/Scripts/Entorno/BrumaVolumen.cs) | La bruma volumetrica: el pase que recorre el aire de cada pixel (el sombreador es Resources/Bruma/BrumaVolumen). La maneja Bruma.cs, que decide cuanta hay y de que color. |
| [RuidoBruma.cs](../Assets/_Posuying/Scripts/Entorno/RuidoBruma.cs) | La forma de los bancos de bruma: un cubo de ruido que se repite sin costuras en las tres direcciones. R: manchas anchas; G: jirones finos. Se calcula al arrancar (unas centesimas de segundo), asi no hace falta guardar otro archivo en el proyecto. |

## Scripts/Gore

| Script | Qué hace |
|---|---|
| [AjustesGore.cs](../Assets/_Posuying/Scripts/Gore/AjustesGore.cs) | Ajustes del desmembramiento. Vive en Resources/Gore/AjustesGore para poder cargarlo sin referencias en la escena; si falta, se usan estos valores. Lo crea y lo rellena Posuying > Gore > Montar recursos. |
| [Arrastrarse.cs](../Assets/_Posuying/Scripts/Gore/Arrastrarse.cs) | Enemigo sin alguna pierna: cae al suelo y sigue avanzando a rastras. |
| [Desmembrable.Heridas.cs](../Assets/_Posuying/Scripts/Gore/Desmembrable.Heridas.cs) | Las heridas de bala: marcas en la piel antes de perder el miembro. |
| [Desmembrable.cs](../Assets/_Posuying/Scripts/Gore/Desmembrable.cs) | Corta miembros de un enemigo: vida por miembro, corte de la malla, munon y trozo que cae. |
| [SangreEnHoja.cs](../Assets/_Posuying/Scripts/Gore/SangreEnHoja.cs) | La sangre que se queda en la hoja del machete. Una lamina transparente pegada a cada cara: cada corte la llena un poco mas y se va secando hasta desaparecer. Respeta la opcion "Sangre" del menu. |
| [TrozoGore.cs](../Assets/_Posuying/Scripts/Gore/TrozoGore.cs) | Un miembro cortado que vuela y se queda en el suelo. Es solo visual y de cada maquina: no viaja por la red. Se borra a los 'vidaTrozo' segundos o antes, si ya hay demasiados en el mundo. |

## Scripts/Inventario

| Script | Qué hace |
|---|---|
| [CatalogoObjetosSoltados.cs](../Assets/_Posuying/Scripts/Inventario/CatalogoObjetosSoltados.cs) | Los prefabs de lo que puede quedar tirado en el suelo (municion, botiquin y la mochila de un jugador caido), en un solo sitio de la escena. |
| [HealPickup.cs](../Assets/_Posuying/Scripts/Inventario/HealPickup.cs) | Botiquin del mundo. Necesita un Collider con IsTrigger y un NetworkObject. |
| [Inventory.cs](../Assets/_Posuying/Scripts/Inventario/Inventory.cs) | Inventario del jugador, sincronizado por red. |
| [InventoryHUD.cs](../Assets/_Posuying/Scripts/Inventario/InventoryHUD.cs) | Dibuja la hotbar automaticamente bajo un contenedor UI. Solo hay que asignar el Inventory y un objeto UI vacio (container). |
| [InventoryPanel.cs](../Assets/_Posuying/Scripts/Inventario/InventoryPanel.cs) | La ventana del inventario (TAB): mochila y cinturon a la izquierda, y a la derecha la ficha del objeto elegido con lo que se puede hacer con el. |
| [InventorySlotButton.cs](../Assets/_Posuying/Scripts/Inventario/InventorySlotButton.cs) | Un hueco del inventario: avisa a la ventana de lo que hace el raton (o el dedo) sobre el. Lo crea InventoryPanel por codigo; no hay que ponerlo a mano. |
| [ItemData.cs](../Assets/_Posuying/Scripts/Inventario/ItemData.cs) | Ficha de un objeto del inventario (ScriptableObject): nombre, icono, tipo, cuanto se apila, si se conserva al caer. |
| [ItemDatabase.cs](../Assets/_Posuying/Scripts/Inventario/ItemDatabase.cs) | Catalogo de todos los objetos del juego. Por la red no pueden viajar ScriptableObjects, solo datos simples, asi que mandamos un numero (la posicion en esta lista) y cada maquina lo traduce a su ItemData usando este mismo catalogo. |
| [ItemPickup.cs](../Assets/_Posuying/Scripts/Inventario/ItemPickup.cs) | Objeto recogible del mundo. Necesita un Collider con IsTrigger y un NetworkObject. |
| [ObjetoSoltado.cs](../Assets/_Posuying/Scripts/Inventario/ObjetoSoltado.cs) | Algo tirado en el suelo (municion, cartuchos, botiquin, mochila) que se recoge al pasar por encima. |

## Scripts/Jugador

| Script | Qué hace |
|---|---|
| [ArmasVista.cs](../Assets/_Posuying/Scripts/Jugador/ArmasVista.cs) | El arma en la mano del cuerpo entero de un jugador: es la que ven los demas. |
| [ArmsSwayAndBob.cs](../Assets/_Posuying/Scripts/Jugador/ArmsSwayAndBob.cs) | Balanceo de los brazos en primera persona al andar y al girar la camara. |
| [AspectoJugador.cs](../Assets/_Posuying/Scripts/Jugador/AspectoJugador.cs) | El aspecto de cada jugador: traje, color del uniforme y accesorios. Lo elige su dueno en la taquilla de la sala de espera y lo ven todos. |
| [CambioArma.cs](../Assets/_Posuying/Scripts/Jugador/CambioArma.cs) | Que arma lleva el jugador en la mano. |
| [FirstPersonCamera.cs](../Assets/_Posuying/Scripts/Jugador/FirstPersonCamera.cs) | Camara en primera persona: giro con raton, mando o dedo. |
| [Flashlight.cs](../Assets/_Posuying/Scripts/Jugador/Flashlight.cs) | Linterna del jugador. La luz debe ser un Spot Light hijo de la camara, asi apunta automaticamente hacia donde mira el jugador. |
| [ManoMachete.cs](../Assets/_Posuying/Scripts/Jugador/ManoMachete.cs) | El machete en primera persona. Dos formas de llevarlo, una por componente: - Golpe rapido con un arma en la mano: lo saca la izquierda, corta y lo guarda. - Empunado (sin arma elegida, ver CambioArma) |
| [ModoEspectador.cs](../Assets/_Posuying/Scripts/Jugador/ModoEspectador.cs) | Modo espectador: cuando tu jugador queda ELIMINADO (sin vidas de equipo) y aun quedan companeros en pie, la camara pasa a seguirles en vez de quedarse mirando tu cadaver. Clic izquierdo o derecho (o las flechas) cambian de companero. |
| [NetworkPlayer.cs](../Assets/_Posuying/Scripts/Jugador/NetworkPlayer.cs) | Va en el prefab del jugador, junto a NetworkObject. Cada maquina recibe una copia de CADA jugador conectado; este script decide cual de esas copias controlas tu (la "owner") y apaga el control en las demas. |
| [PasosRemotos.cs](../Assets/_Posuying/Scripts/Jugador/PasosRemotos.cs) | Los pasos de OTRO jugador, tal como se oyen en esta maquina. |
| [Pertenencias.cs](../Assets/_Posuying/Scripts/Jugador/Pertenencias.cs) | Lo que lleva encima el jugador cuando cae, y la municion que recoge. |
| [PlayerCameraMotion.cs](../Assets/_Posuying/Scripts/Jugador/PlayerCameraMotion.cs) | Movimiento procedural de la camara del jugador. Refactor de RealisticPOVCamera (Rui): mismas capas principales, en ~1/3 del codigo. |
| [PlayerCombat.cs](../Assets/_Posuying/Scripts/Jugador/PlayerCombat.cs) | Cuerpo a cuerpo: tajo del machete y empujon a los enemigos pegados. |
| [PlayerController.cs](../Assets/_Posuying/Scripts/Jugador/PlayerController.cs) | Movimiento del jugador: andar, correr, agacharse, saltar, trepar, aguante, caidas y pasos. |
| [PlayerDownedState.cs](../Assets/_Posuying/Scripts/Jugador/PlayerDownedState.cs) | Estado de "abatido" del jugador y reanimacion entre companeros. |
| [PlayerName.cs](../Assets/_Posuying/Scripts/Jugador/PlayerName.cs) | Nombre visible de cada jugador, compartido por red. Lo escribe su dueno al aparecer y lo leen todos. |
| [PlayerProfile.cs](../Assets/_Posuying/Scripts/Jugador/PlayerProfile.cs) | Nombre que el jugador elige para si mismo, guardado en el equipo para no tener que escribirlo en cada partida. |
| [SpectatorCameraVisual.cs](../Assets/_Posuying/Scripts/Jugador/SpectatorCameraVisual.cs) | Ponlo en la camara de espectador y en la de killcam. Ajusta su culling mask para que vea el cuerpo de tercera persona de TODOS los jugadores (incluido el local) y nunca las manos de primera persona. |

## Scripts/Jugador/Animacion

| Script | Qué hace |
|---|---|
| [PlayerAnimation.cs](../Assets/_Posuying/Scripts/Jugador/Animacion/PlayerAnimation.cs) | Cambia el set de animaciones segun el arma que porta el jugador y alimenta los parametros de combate del Animator. |
| [PlayerProceduralAim.cs](../Assets/_Posuying/Scripts/Jugador/Animacion/PlayerProceduralAim.cs) | Movimiento procedural del torso, encima de lo que escriba el Animator. |
| [PlayerProceduralFeet.cs](../Assets/_Posuying/Scripts/Jugador/Animacion/PlayerProceduralFeet.cs) | Foot IK: adapta al terreno el pie que la ANIMACION tiene apoyado, y deja libre el que va por el aire. Baja la cadera cuando hace falta para alcanzar un pie que queda mas abajo (escalones, rampas). |
| [PlayerProceduralHands.cs](../Assets/_Posuying/Scripts/Jugador/Animacion/PlayerProceduralHands.cs) | Hand IK: fija las manos del cuerpo de tercera persona a los puntos de agarre del arma equipada. |
| [PlayerVisual.cs](../Assets/_Posuying/Scripts/Jugador/Animacion/PlayerVisual.cs) | Decide que modelo del jugador ve cada camara. |

## Scripts/Jugador/Aspecto

| Script | Qué hace |
|---|---|
| [CatalogoAspecto.cs](../Assets/_Posuying/Scripts/Jugador/Aspecto/CatalogoAspecto.cs) | Lo que se puede personalizar del personaje: trajes, colores y accesorios. Lo leen AspectoJugador (para vestir a cada jugador) y la taquilla de la sala (para ensenar las opciones). Vive en Resources/Personaje/CatalogoAspecto. |
| [DatosAspecto.cs](../Assets/_Posuying/Scripts/Jugador/Aspecto/DatosAspecto.cs) | Lo que lleva puesto un jugador: indices del CatalogoAspecto. |
| [PoseSala.cs](../Assets/_Posuying/Scripts/Jugador/Aspecto/PoseSala.cs) | Pose de reposo de un jugador mientras esta en la sala de espera: en vez de la de apuntar con el arma, una animacion de reposo (CatalogoAspecto.posesSala). |
| [PreferenciasAspecto.cs](../Assets/_Posuying/Scripts/Jugador/Aspecto/PreferenciasAspecto.cs) | El aspecto que tiene elegido el jugador de ESTE equipo. |

## Scripts/NPC

| Script | Qué hace |
|---|---|
| [NpcDirector.cs](../Assets/_Posuying/Scripts/NPC/NpcDirector.cs) | Mantiene un grupo de supervivientes NPC por el mapa. |
| [NpcNames.cs](../Assets/_Posuying/Scripts/NPC/NpcNames.cs) | Nombres para los supervivientes controlados por la maquina. |
| [NpcSurvivor.cs](../Assets/_Posuying/Scripts/NPC/NpcSurvivor.cs) | Superviviente controlado por la maquina: hace de "companero de mentira". |

## Scripts/Nucleo

| Script | Qué hace |
|---|---|
| [Character.cs](../Assets/_Posuying/Scripts/Nucleo/Character.cs) | Clase base de jugadores, enemigos y NPC: vida en red, dano, curacion, aguante y muerte. |
| [IPassiveRegenerator.cs](../Assets/_Posuying/Scripts/Nucleo/IPassiveRegenerator.cs) | Interfaz de quien regenera algo con el tiempo (la implementa PlayerController). |
| [RagdollDeath.cs](../Assets/_Posuying/Scripts/Nucleo/RagdollDeath.cs) | Muerte con ragdoll al estilo Punisher (PS2, 2004): se lanza un clip de muerte muy corto y, antes de que termine, el control pasa a la fisica. El cuerpo no "reproduce una caida", la caida ocurre de verdad. |

## Scripts/Partida

| Script | Qué hace |
|---|---|
| [DisparadorFinal.cs](../Assets/_Posuying/Scripts/Partida/DisparadorFinal.cs) | Punto de la escena que lanza el final del juego en cuanto un jugador lo pisa. |
| [EstadisticasPartida.cs](../Assets/_Posuying/Scripts/Partida/EstadisticasPartida.cs) | Lleva la cuenta de lo que hace cada jugador durante la partida (bajas, veces que cae, companeros que levanta) y, cuando termina, reparte el resumen a todos para la pantalla de resultados. |
| [FinDelJuego.cs](../Assets/_Posuying/Scripts/Partida/FinDelJuego.cs) | Final del juego: cuando se completa la linea de misiones, todos los jugadores salen de la partida y pasan a la escena del final, que reproduce el video. |
| [MatchManager.cs](../Assets/_Posuying/Scripts/Partida/MatchManager.cs) | Lleva las vidas compartidas del equipo y decide cuando se acaba la partida. Es autoridad del servidor, como la vida de los personajes. |
| [MisionBomba.cs](../Assets/_Posuying/Scripts/Partida/MisionBomba.cs) | La mision de Historia: coger la bomba (2.o tercio), colocarla (3.er tercio) y escapar por el primero antes de que explote. |
| [PlatoSala.cs](../Assets/_Posuying/Scripts/Partida/PlatoSala.cs) | Plato de la sala de espera: un estudio a oscuras, lejos del mapa, donde se ve a los jugadores antes de la partida. Suelo de hormigon que se pierde en la bruma, un foco calido de frente, dos contraluces frios y algo de atrezo en la penumbra. |
| [ProgresoTercios.cs](../Assets/_Posuying/Scripts/Partida/ProgresoTercios.cs) | Hasta que tercio del mapa ha llegado el equipo. |
| [PuntoBomba.cs](../Assets/_Posuying/Scripts/Partida/PuntoBomba.cs) | Los dos sitios de la mision de la bomba (ver MisionBomba): - Recoger: donde esta la bomba al empezar. Se coge pasando por encima. - Colocar: donde hay que ponerla. Se coloca con una tecla estando dentro. |
| [SalaEspera.cs](../Assets/_Posuying/Scripts/Partida/SalaEspera.cs) | Sala de espera antes de la partida, al estilo de Fortnite: al crear o unirse no se aparece directamente en el mapa, sino en una sala donde se ve a todos los jugadores de pie, uno al lado de otro. |
| [SpawnManager.cs](../Assets/_Posuying/Scripts/Partida/SpawnManager.cs) | Gestiona los puntos de aparicion y elige donde reaparecer. |
| [SpawnPoint.cs](../Assets/_Posuying/Scripts/Partida/SpawnPoint.cs) | Marcador de punto de aparicion. Se coloca en un GameObject vacio. La flecha del gizmo indica hacia donde mirara el jugador al reaparecer. |
| [Teletransportador.cs](../Assets/_Posuying/Scripts/Partida/Teletransportador.cs) | Zona que teletransporta al jugador que la cruza a otro punto del mapa. |
| [ZonaTercio.cs](../Assets/_Posuying/Scripts/Partida/ZonaTercio.cs) | Volumen que marca que parte del mapa pertenece a un tercio. |

## Scripts/Red

| Script | Qué hace |
|---|---|
| [Cuenta.cs](../Assets/_Posuying/Scripts/Red/Cuenta.cs) | La cuenta del jugador en los servicios de Unity: usuario y contrasena. |
| [Lanzador.cs](../Assets/_Posuying/Scripts/Red/Lanzador.cs) | Enlace del juego con su launcher de Windows: recoge la cuenta con la que se ha entrado alli. El launcher es un programa aparte (carpeta Launcher/, guia en Docs/09-launcher.md). |
| [Licencia.cs](../Assets/_Posuying/Scripts/Red/Licencia.cs) | ¿Tiene esta cuenta el juego? Lo decide el servidor de Unity (Cloud Code, ver Assets/_Posuying/CloudCode), nunca el propio juego |
| [NetworkReset.cs](../Assets/_Posuying/Scripts/Red/NetworkReset.cs) | Reinicio total de la capa de red. |
| [NetworkUI.cs](../Assets/_Posuying/Scripts/Red/NetworkUI.cs) | Controla el menu DENTRO de la partida (tecla Escape): cuando esta abierto y la desconexion. |
| [OnlineSession.cs](../Assets/_Posuying/Scripts/Red/OnlineSession.cs) | Conexion por internet con Unity Multiplayer Services (Relay + codigo de partida). El host crea una sesion y recibe un codigo; el companero entra con ese codigo, sin necesidad de IPs ni de abrir puertos en el router. |
| [PersistentPlayerId.cs](../Assets/_Posuying/Scripts/Red/PersistentPlayerId.cs) | Identificador estable de cada jugador, que sobrevive a un cambio de host. |
| [SessionCleanup.cs](../Assets/_Posuying/Scripts/Red/SessionCleanup.cs) | Borra las partidas "fantasma" que quedan cuando el juego se cierra de golpe. |
| [WorldMigrationHandler.cs](../Assets/_Posuying/Scripts/Red/WorldMigrationHandler.cs) | Puente entre nuestro guardado del mundo y la migracion de host de Unity. |
| [WorldRestorer.cs](../Assets/_Posuying/Scripts/Red/WorldRestorer.cs) | Fotografia el mundo mientras somos host, y lo reconstruye si nos toca serlo tras una migracion. |
| [WorldState.cs](../Assets/_Posuying/Scripts/Red/WorldState.cs) | Fotografia completa de la partida, convertida a bytes para poder mandarsela al nuevo host cuando el anterior se cae. |

## Scripts/Sistemas

| Script | Qué hace |
|---|---|
| [AlertSystem.cs](../Assets/_Posuying/Scripts/Sistemas/AlertSystem.cs) | Avisos entre enemigos: uno te ve y los demas saben donde. Pizarra que se consulta, sin eventos. |
| [HidingSpot.cs](../Assets/_Posuying/Scripts/Sistemas/HidingSpot.cs) | Un escondite: matorrales, un hueco entre contenedores, debajo de una escalera. Se pone en un objeto vacío con un Collider marcado como trigger. |
| [NoiseSystem.cs](../Assets/_Posuying/Scripts/Sistemas/NoiseSystem.cs) | Ruidos del mundo (pasos, disparos, golpes) con posicion y alcance. Los enemigos que oyen consultan aqui. |
| [NotClimbable.cs](../Assets/_Posuying/Scripts/Sistemas/NotClimbable.cs) | Marca un objeto como NO escalable: el jugador chocara contra el en vez de trepar. Se pone en el objeto (o en su padre) que tenga el Collider. |
| [Perception.cs](../Assets/_Posuying/Scripts/Sistemas/Perception.cs) | Las dos preguntas de "¿me ve?" que comparten varios enemigos: si algo cae dentro de un cono de visión, y si hay algo por medio que lo tape. |
| [PlayerNoise.cs](../Assets/_Posuying/Scripts/Sistemas/PlayerNoise.cs) | El ruido que hace un jugador. Va en el prefab del Player. |
| [TankForbiddenZone.cs](../Assets/_Posuying/Scripts/Sistemas/TankForbiddenZone.cs) | Zona donde el Tanque no cabe: interiores de edificios, pasillos, sótanos. |

## Scripts/Twitch

| Script | Qué hace |
|---|---|
| [CableTwitch.cs](../Assets/_Posuying/Scripts/Twitch/CableTwitch.cs) | La conexion (WebSocket) por la que ChatTwitch lee el chat. Solo mueve texto: lo que significa lo sabe ChatTwitch. En PC y movil va en otro hilo; en el navegador, con Plugins/WebGL/ChatTwitch.jslib. Todos los metodos se llaman desde el hilo del juego. |
| [ChatTwitch.cs](../Assets/_Posuying/Scripts/Twitch/ChatTwitch.cs) | Lee el chat de un canal de Twitch. SOLO LEE: no escribe, no necesita cuenta, clave ni permiso de nadie (entra como invitado anonimo "justinfan", igual que quien mira un directo sin registrarse). Por eso basta con el nombre del canal. |
| [EventosTwitch.cs](../Assets/_Posuying/Scripts/Twitch/EventosTwitch.cs) | Todo lo que puede hacer el chat, en una tabla: como se llama, con que orden se pide, si ayuda o fastidia y cuanto dura. Lo que hace cada uno esta en ModoTwitch.Aplicar. |
| [ModoTwitch.cs](../Assets/_Posuying/Scripts/Twitch/ModoTwitch.cs) | El chat de Twitch dentro de la partida: vota lo que pasa, da ordenes y presta su nombre a los zombis. Lo enciende el anfitrion en la sala de espera, con el tono que quiera. |
| [PanelTwitch.cs](../Assets/_Posuying/Scripts/Twitch/PanelTwitch.cs) | Lo del chat de Twitch en la pantalla de juego, a la derecha: la votacion con sus votos y el tiempo que queda, quien ha ganado, y debajo los efectos que siguen en marcha. |

## Scripts/UI

| Script | Qué hace |
|---|---|
| [BotonMenu.cs](../Assets/_Posuying/Scripts/UI/BotonMenu.cs) | Aspecto animado de los botones del menu: al pasar por encima (o elegirlo con el mando) cambia de color con suavidad, aparece la linea de acento y, en la navegacion, el texto se desplaza un poco. |
| [ChatJuego.cs](../Assets/_Posuying/Scripts/UI/ChatJuego.cs) | Chat de texto de la partida. |
| [EscenaFinal.cs](../Assets/_Posuying/Scripts/UI/EscenaFinal.cs) | Escena del final del juego: reproduce el video y vuelve al menu. |
| [EstiloHud.cs](../Assets/_Posuying/Scripts/UI/EstiloHud.cs) | Piezas comunes del HUD de partida, para que todo parezca del mismo juego: mismos colores y letra que los menus (EstiloMenu), sin cajas negras ni Arial. |
| [EstiloMenu.cs](../Assets/_Posuying/Scripts/UI/EstiloMenu.cs) | Identidad visual de los menus: colores, tipografias y texturas generadas. Todo el menu se construye por codigo, asi que cambiar el aspecto es cambiar esto. |
| [FeedbackCombate.cs](../Assets/_Posuying/Scripts/UI/FeedbackCombate.cs) | Lo que te dice la pantalla durante el combate: - AL ACERTAR: marca en la reticula (roja si el tiro mata) y el dano en un numero que sube desde el punto de impacto. - AL RECIBIR: fogonazo rojo en los bordes y un arco hacia quien te ha pegado. - CON POCA VIDA |
| [FondoMenu.cs](../Assets/_Posuying/Scripts/UI/FondoMenu.cs) | Fondo vivo del menu de inicio: la camara del menu recorre despacio unas calles del mapa metidas en la bruma, plano a plano, con un fundido a negro entre planos. Sustituye a la imagen fija de antes. |
| [FpsCounter.cs](../Assets/_Posuying/Scripts/UI/FpsCounter.cs) | Contador de fotogramas por segundo, arriba a la derecha. Se enciende y se apaga desde Opciones > Graficos. |
| [Fundido.cs](../Assets/_Posuying/Scripts/UI/Fundido.cs) | Fundido a negro de toda la pantalla, por encima de cualquier interfaz. Se crea solo la primera vez que se usa y vive toda la sesion. |
| [GuiaJugador.cs](../Assets/_Posuying/Scripts/UI/GuiaJugador.cs) | Ayuda para quien juega por primera vez: nadie le habia dicho que tecla hace que. |
| [HUD.cs](../Assets/_Posuying/Scripts/UI/HUD.cs) | HUD propio: vida, aguante, municion, arma, reticula y objetivo (ObjetivoHud) que mandan Historia o Arcade. |
| [MainMenuUI.cs](../Assets/_Posuying/Scripts/UI/MainMenuUI.cs) | Pantalla inicial del juego: crear partida, buscar partidas abiertas, entrar por codigo y opciones. Se construye por codigo sobre el Canvas. |
| [MainMenuUISala.cs](../Assets/_Posuying/Scripts/UI/MainMenuUISala.cs) | La parte de MainMenuUI que dibuja la sala de espera y la taquilla. |
| [MainMenuUITwitch.cs](../Assets/_Posuying/Scripts/UI/MainMenuUITwitch.cs) | La parte de MainMenuUI que dibuja la tarjeta y el panel de Twitch en la sala de espera. |
| [Marcadores.cs](../Assets/_Posuying/Scripts/UI/Marcadores.cs) | Marcadores ("ping"): con una tecla (Q por defecto, se cambia en Opciones > Controles) senalas lo que tienes en el centro de la pantalla y todo el equipo ve la marca, con tu nombre y a que distancia esta, aunque quede fuera de vista. |
| [MatchHUD.cs](../Assets/_Posuying/Scripts/UI/MatchHUD.cs) | Pantalla de derrota (y de victoria en Arcade): resultados y botones de reiniciar o volver al menu. (Vidas, abatido y reanimacion los pintan TeamHUD y HUD.) |
| [MenuCamera.cs](../Assets/_Posuying/Scripts/UI/MenuCamera.cs) | Camara de la escena que se usa solo antes de conectarse (menu de Host/Cliente). En cuanto aparece nuestro jugador en red, se apaga para no estorbar a su camara. |
| [Minimap.cs](../Assets/_Posuying/Scripts/UI/Minimap.cs) | Minimapa de puntos, abajo a la izquierda. |
| [Notifications.cs](../Assets/_Posuying/Scripts/UI/Notifications.cs) | Avisos que aparecen arriba en pantalla y se desvanecen solos ("Alex se ha unido a la partida", "Alex ha caido"...). |
| [PlayerNameTags.cs](../Assets/_Posuying/Scripts/UI/PlayerNameTags.cs) | Etiqueta con el nombre de cada companero flotando sobre su cabeza. |
| [Portapapeles.cs](../Assets/_Posuying/Scripts/UI/Portapapeles.cs) | Copiar texto al portapapeles en todas las plataformas. En el navegador GUIUtility.systemCopyBuffer no llega al portapapeles real: se usa Plugins/WebGL/Portapapeles.jslib. |
| [StealthHUD.cs](../Assets/_Posuying/Scripts/UI/StealthHUD.cs) | Aviso de si estás escondido o no. |
| [TeamHUD.cs](../Assets/_Posuying/Scripts/UI/TeamHUD.cs) | Equipo, arriba a la izquierda: vidas compartidas (un rombo por vida) y debajo los companeros y NPC con su nombre y su vida. Se ve aunque esten lejos. |
| [UIState.cs](../Assets/_Posuying/Scripts/UI/UIState.cs) | Estado global de las interfaces que "roban" el raton al juego. Sirve para que el menu de red y el inventario no se peleen por el cursor y para que el jugador no se mueva mientras hay una ventana abierta. |
