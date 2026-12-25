# Posuying

[![Revisión](https://github.com/NKN505/Posuying/actions/workflows/revision.yml/badge.svg?branch=dev)](https://github.com/NKN505/Posuying/actions/workflows/revision.yml)

Juego de terror cooperativo online (hasta 4 jugadores) en primera persona, hecho en Unity 6.
Dos modos: **Historia** (un mapa hecho a mano, dividido en tres tercios) y **Arcade** (mapas generados).

## Documentación

| Documento | Para saber |
|---|---|
| [Código](Docs/01-codigo.md) | Cómo se reparte el código y qué clase manda en cada cosa |
| [Unity](Docs/02-unity.md) | Escenas, prefabs, datos, menús propios, gráficos |
| [Wwise](Docs/03-wwise.md) | Eventos, buses, música adaptativa, bancos |
| [Red y nube](Docs/04-red-y-nube.md) | Multijugador, cambio de anfitrión, cuentas y licencias |
| [Builds y pruebas](Docs/05-builds-y-pruebas.md) | Compilar en cada plataforma y probar con dos copias |
| [Recetas](Docs/06-recetas.md) | Añadir un enemigo, un arma, un objeto, un sonido, un bloque |
| [Trampas](Docs/07-trampas.md) | Fallos que ya costaron tiempo y cómo no repetirlos |
| [Estado](Docs/08-estado.md) | Qué es provisional y qué falta por hacer o probar |
| [Launcher](Docs/09-launcher.md) | El programa de Windows que instala y actualiza el juego, y cómo publicar una versión |
| [Catálogo de scripts](Docs/catalogo-scripts.md) | Los 200 scripts, uno a uno |
| [Bitácora](Docs/bitacora.md) | Qué se ha hecho, cuándo y por qué |

Todo junto, con índice: [Posuying-Bitacora.pdf](Docs/Posuying-Bitacora.pdf).

Si usas una IA para trabajar en el proyecto, que empiece por [AGENTS.md](AGENTS.md).

## Empezar

1. Instala **Unity 6000.0.44f1** (con los módulos Android y Web si vas a compilar para ellos) y **Git LFS**.
2. Clona el repositorio y ejecuta `git lfs pull`: audio, modelos y texturas grandes van por LFS.
3. Abre la carpeta en Unity y la escena `Assets/_Posuying/Escenas/Mapa/Mapa.unity`. El menú sale en esa misma escena.
4. Para probar solo, sin internet: dale a Play y pulsa **F1** (crea una partida local). Con otra copia del juego, **F2** se une a ella.
5. Solo si vas a tocar sonido: **Wwise 2025.1.11** y el proyecto `Posuying_WwiseProject/Posuying_WwiseProject.wproj`.

## Carpetas de la raíz

| Carpeta | Qué hay |
|---|---|
| `Assets/_Posuying` | Todo lo nuestro: código, escenas, prefabs, arte y datos |
| `Assets/Terceros` | Modelos, animaciones y plantillas compradas o descargadas |
| `Assets/Wwise` | Integración de Wwise. No se edita a mano |
| `Assets/Settings` | Ajustes de URP (calidad PC y Mobile) |
| `Assets/WebGLTemplates/PosuyingPWA` | Página que envuelve la versión web |
| `Launcher` | Launcher de Windows. No es de Unity: se compila aparte |
| `Posuying_WwiseProject` | Proyecto de Wwise, audios originales y bancos generados |
| `FuentesArte` | Fuentes de Blender y scripts que generan modelos y sonidos |
| `Claude outputs` | Material de trabajo: audios de origen, pruebas de música y capturas. El juego no lo usa |
| `.claude` | Servidor local para probar la versión web |
| `.github` | [Comprobaciones automáticas](Docs/05-builds-y-pruebas.md#comprobaciones-automáticas-en-github) en cada subida |
| `Docs` | Esta documentación |
| `Builds` | Lo compilado. No va a git |

**El repositorio es público.** No subas contraseñas, claves ni recursos que no se puedan redistribuir.
