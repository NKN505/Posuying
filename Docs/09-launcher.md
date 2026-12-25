# Launcher de Windows

Un programa aparte que instala el juego, lo mantiene al día y lleva la cuenta, la licencia y los gráficos.
**Solo Windows:** en web, Android, Mac y Linux todo sigue dentro del juego.

![El launcher, con el juego al día](img/launcher.jpg)

Está en la carpeta `Launcher/`, en C# y WPF sobre .NET Framework 4.8, que ya viene con Windows 10 y 11. Es un solo `.exe` de 0,6 MB: sin instalador y sin permisos de administrador.

## Qué ofrece

| Sección | Qué hay |
|---|---|
| Inicio | Novedades de la última versión |
| Cuenta | Entrar, crear cuenta, ver la licencia y canjear un código. Los administradores crean códigos |
| Gráficos | Perfil, resolución, pantalla completa, límite de FPS, bruma y escala. Son los mismos ajustes que Opciones › Gráficos |
| Instalación | Carpeta del juego, verificar archivos, ver el registro y desinstalar |

- El botón grande dice siempre lo que toca: instalar, actualizar, reparar o jugar.
- Actualizar baja solo los paquetes que han cambiado. Si se corta, sigue donde estaba, y el juego que había no se toca hasta tenerlo todo comprobado.
- El juego puede ir en cualquier disco. Si ya hay una copia, se señala su carpeta y no se vuelve a descargar.
- El launcher también se actualiza solo.
- **La licencia no impide abrir el juego.** Qué incluye cada versión lo tienen que decidir el juego y el servidor, no el launcher.

## Publicar una versión

1. En Unity, **Posuying › Launcher › Preparar versión**. Pide el número y las novedades, hace la build y deja los archivos en `Builds/Launcher/v<versión>`. Tarda un par de minutos y no sube nada.
2. Se abre la página de GitHub ya rellena. Arrastra **todos** los archivos de esa carpeta y pulsa «Publish release», sin marcar «pre-release».
3. Sube a git el número de versión nuevo (`ProjectSettings/ProjectSettings.asset`).
4. Compila la web y Android **con el mismo código y la misma versión**. Si no, no podrán jugar con los de Windows: la sala rechaza versiones distintas.

A un jugador nuevo se le pasa este enlace, que siempre da la última: `https://github.com/NKN505/Posuying/releases/latest/download/PosuyingLauncher.exe`

| Ojo con | Por qué |
|---|---|
| **No borrar versiones antiguas de GitHub** | Los paquetes que no cambian se siguen bajando de la versión en la que se subieron |
| Si cambias el launcher, sube `<Version>` en `PosuyingLauncher.csproj` | Sin eso, quien ya lo tiene no recibe el nuevo |
| Hace falta el [SDK de .NET](https://dotnet.microsoft.com/download) | Compila el launcher. No viene con Unity |
| «Windows protegió su PC», la primera vez | El `.exe` no está firmado (el certificado es de pago). Más información › Ejecutar de todas formas |

La primera instalación baja unos 700 MB y ocupa 1,4 GB.

## Cómo pasa la sesión al juego

El launcher abre el juego con dos variables de entorno, `POSUYING_LAUNCHER` y `POSUYING_SESION`. `Red/Lanzador.cs` las lee y las borra al arrancar, y `Red/Cuenta.cs` entra con esa sesión. No van en la línea de comandos porque ahí se ven desde el Administrador de tareas. La contraseña no se guarda ni se pasa.

| Cómo se abre | Qué pasa |
|---|---|
| Desde el launcher | Sin pestaña CUENTA: ya se ha entrado |
| El `.exe` de un juego que instaló el launcher | Se abre el launcher. Con `-sinlauncher`, no |
| Una copia suelta o una build de desarrollo | Como siempre, con su pestaña CUENTA |

## Dónde guarda las cosas

| Qué | Dónde |
|---|---|
| El launcher | `%LOCALAPPDATA%\Programs\Posuying` |
| El juego | La carpeta que elija el jugador. De entrada, `Juego`, dentro de la anterior |
| Versión instalada y descargas a medias | `_launcher`, dentro de la carpeta del juego |
| Sesión cifrada, preferencias y registro (`launcher.log`) | `%LOCALAPPDATA%\PosuyingLauncher` |
| Ajustes gráficos | Donde los guarda el juego: el registro de Windows |

## El código

| Archivo | Qué hace |
|---|---|
| `Nucleo/Motor.cs` | Qué está pasando y qué toca hacer. La ventana solo lo pinta. **Empieza por aquí** |
| `Nucleo/Versiones.cs` | Descargar, comprobar, instalar, mover y quitar |
| `Nucleo/Instalacion.cs` | Carpetas, accesos directos y desinstalar |
| `Nucleo/Manifiesto.cs` | `version.json`: qué archivos tiene una versión y en qué paquete va cada uno |
| `Nucleo/Cuenta.cs`, `Licencia.cs` | Los mismos servicios de Unity que usa el juego |
| `Nucleo/Graficos.cs`, `PreferenciasJuego.cs` | Leen y escriben los ajustes del juego |
| `Interfaz/` | La ventana y sus cuatro páginas |
| `Publicador/` | Reparte la build en paquetes. Lo usa «Preparar versión» |

**Si tocas algo:**

- Las claves y listas de `GameSettings.cs` están repetidas en `Nucleo/Graficos.cs`. Cambia las dos.
- No preguntes por la licencia con el juego abierto: le anularía el ticket.
- Si `version.json` cambia tanto que un launcher viejo no lo entendería, sube `FormatoActual` en `Manifiesto.cs` y `<Version>` del launcher. Los viejos se renuevan antes de leer el resto.

## Probarlo sin publicar

En `Launcher/`, `dotnet build PosuyingLauncher.csproj -c Debug`. Solo esa versión admite estas opciones:

| Opción | Qué hace |
|---|---|
| `-pruebas <carpeta>` | Lo guarda todo ahí, sin tocar nada del equipo |
| `-servidor <dirección>` | Busca las versiones ahí y no en GitHub |
| `-anonima <perfil>` | Entra con la sesión anónima de ese perfil del juego |
| `-freno <ms>` | Mover el juego a otro disco va más despacio, para probar a pararlo |

Para montar un GitHub de mentira con una build, desde la carpeta `Launcher`:

```
dotnet build Publicador/Publicador.csproj -c Release
Publicador\bin\Release\net48\Publicador.exe -juego <build> -launcher bin\Debug\net48\PosuyingLauncher.exe
    -version 0.9.0 -salida C:\web\releases\download\v0.9.0 -completa -pruebas http://127.0.0.1:8000
```

Copia el `version.json` que sale a `C:\web\releases\latest\download`, y arranca el servidor y el launcher:

```
python -m http.server 8000 -d C:\web
bin\Debug\net48\PosuyingLauncher.exe -pruebas C:\pruebas -servidor http://127.0.0.1:8000
```

Lo que salga con `-pruebas` **no se puede publicar**: sus direcciones apuntan a ese servidor.
