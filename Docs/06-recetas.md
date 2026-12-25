# Recetas

## Añadir un enemigo

1. Script en `Enemigos/Horda` o `Enemigos/Complejos` que herede de `EnemyBehaviour`. Lo único obligatorio es `Chase()`.
2. Al fijar `agent.speed`, multiplica por `FactorVelocidad`; el daño que haga, por `FactorDano`. Así afecta perder miembros.
3. Duplica el prefab del enemigo más parecido de `Prefabs/Enemigos` y cambia modelo y script. Deja la raíz **activa**.
4. Registra el prefab en `Assets/DefaultNetworkPrefabs.asset`.
5. Ejecuta **Posuying › Gore › Montar recursos** para que se le puedan cortar miembros.
6. Si es grande: `SePuedeEmpujar => false`.
7. Que aparezca: en `HordeDirector` (`commonPrefabs` o `specialPrefabs`) o como entrada nueva de `DirectorEspeciales`.
8. Comprueba que las balas le dan en la cabeza: `ZonasCuerpo` reconoce los huesos por su nombre.

## Añadir un arma

1. Script que herede de `ArmaDeFuego` (o de `Weapon`) y escriba `Fire()`.
2. Si usa munición nueva: valor **al final** de `TipoMunicion` y de `TipoSoltado`, prefab de suelo y entrada en `CatalogoObjetosSoltados` (en `MatchManager`).
3. `ItemData` de tipo `Weapon` y añadido **al final** de `ItemDatabase`.
4. Cuélgala apagada del `Weapon Holder` de `Player.prefab`, con su objeto de inventario asignado y `WeaponIKTargets` para las manos.
5. `Editor/MontarEscopeta.cs` es un ejemplo completo hecho por código.

## Añadir un objeto al inventario

1. Project › Create › Inventario › Item, en `Datos/Items`.
2. Añádelo **al final** de `ItemDatabase`. Por la red viaja su posición: si cambias el orden, los objetos se confunden.
3. Para dejarlo en el mapa: prefab con `ItemPickup`, `NetworkObject` y un collider con IsTrigger en la capa Ignore Raycast.

## Añadir un sonido

1. Importa el WAV en Wwise, crea el evento y genera los bancos de **todas** las plataformas.
2. Desde código: `SonidoSuelto.Preparar` al empezar y `SonidoSuelto.Sonar` en el momento.
3. Si es provisional o descargado, apunta autor, licencia y enlace en el `.md` que toque.

## Añadir un bloque al Arcade

1. Defínelo en `Editor/GenerarArcade.cs`, junto a los demás.
2. Si usa un edificio nuevo, pon en `hundir` los metros que hay desde lo más bajo del modelo hasta la línea del suelo. Si no, flotará sobre sus cimientos.
3. Ejecuta **Posuying › Arcade › Generar todo**. Crea el prefab y lo mete en la paleta.
4. Ejecuta **Posuying › Arcade › Comprobar bloques**. Todo tiene que salir a cero, menos las balas que pasan: hasta un 5 % es normal, son objetos que no llegan a la rodilla.
5. Pruébalo con `ModoArcade.semillaFija` puesta.

## Añadir algo que pueda hacer el chat de Twitch

1. Valor nuevo al final de `EventoTwitch` y su línea en `EventosTwitch.Todos`: nombre, orden y aviso, y los segundos si dura un rato.
2. Si ocurre de golpe, su caso en `ModoTwitch.Aplicar`. Si a veces no tiene sentido (curar a quien está sano), también en `SePuede`.
3. Si dura un rato, pregunta `ModoTwitch.Dura(EventoTwitch.X)` donde tenga efecto. Vale en todas las máquinas.
4. Añade la orden a la lista de `Depuracion/PruebaTwitch.cs` y pásala con dos copias.

## Añadir una opción al menú

1. Valor, clave de guardado y aplicación en `Ajustes/GameSettings.cs`.
2. Control en la pestaña de Opciones de `UI/MainMenuUI.cs`.

## Añadir una tecla

1. Valor en `Accion` (`Ajustes/Controles.cs`) y su posición correspondiente en las tres listas: teclas, botones y etiquetas.
2. Si también hace falta en móvil, su botón en `ControlesTactiles.cs`.

## Añadir algo que sobreviva al cambio de anfitrión

1. **Está en un objeto de la escena** (una `NetworkVariable`): en su `OnNetworkSpawn`, ponlo a cero solo si `IsServer && !OnlineSession.SigueLaPartida`. Si cuenta tiempo de red o guarda números de cliente, conviértelo: los dos cambian con el anfitrión.
2. **Se crea durante la partida o es de cada jugador:** campo en `WorldState`, con su escritura y su lectura, y sube `WorldState.Version`. Recógelo en `WorldRestorer.Capture()` y aplícalo al reconstruir.
3. Pruébalo por internet con `-pruebarelevo` ([cómo](05-builds-y-pruebas.md#pruebas-automáticas)). En local no hay cambio de anfitrión.

## Cambiar las texturas provisionales del mapa

1. **Posuying › Mapa de Historia › Quitar texturas** devuelve los colores lisos.
2. Los materiales están en `Arte/Mapa/Materiales`, uno por cada material del FBX.
3. Después busca materiales vacíos en **todos** los prefabs, no solo en la escena: algunos bloques del Arcade usan los del mapa.

## Quitar el aspecto provisional

**Posuying › Aspecto › Desactivar**. Todo lo suyo está en `AspectoVisual.cs`, `AspectoPersonajes.cs`, `Resources/Aspecto` y `Arte/Aspecto`.
