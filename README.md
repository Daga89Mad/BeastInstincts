# Dungeon Beast Instincts

Proyecto Unity (6000.3.24f1, URP) para móviles. Contiene las escenas de mazmorra cooperativa
copiadas de Underveil con todas sus dependencias (scripts, prefabs, materiales, modelos,
texturas, animaciones y ScriptableObjects).

## Escenas
- `Assets/Scenes/Login.unity`, `MenuPrincipal.unity`, `Equipamiento.unity` y `SeleccionEquipo.unity`:
  login, menú principal, equipamiento de personajes y selección de equipo con sala online.
  Se generan desde **Tools ▸ Beast Instincts** (ver `Docs/Login-Firebase.md` y `Docs/Menu-Salas.md`).
- `Assets/Underveil/CharacterCreation/Scenes/CharacterCreation.unity`: creación de personaje (escena inicial). Al confirmar entra en `CoopDungeon3D`.
- `Assets/Underveil/CoopBoard/Scenes/CoopDungeon3D.unity`: tablero 3D por turnos, usa el personaje creado.
- `Assets/Underveil/Coop/Scenes/CoopDungeon.unity`: versión 2D del tablero.

Las salas extra del tablero 3D (BossRoom3D, RectRoom3D, StairsRoom3D...) se generan desde
**Underveil ▸ Coop Board ▸ Regenerar todas las salas** y hay que añadirlas a Build Settings.

## Mapa de cada partida
Al entrar en una partida se genera un mapa nuevo con 4 plantas unidas por el ascensor
(`Assets/Underveil/CoopBoard/Scripts/Map`). En las plantas 1 a 3 hay una sala con ascensor
(LowerRoom3D, StairsRoom3D o Floor1Room3D), una sala normal y un jefe, repartidos al azar.
La planta 4 tiene tres salas propias
(Floor4Room3D, Floor4Hall3D y Floor4Vault3D) y el jefe final (FinalBoss3D).
Además, cada planta tiene 1 o 2 salas trampa (Trap1A3D, Trap1B3D... Trap4B3D).
Las 13 salas, las 8 salas trampa y Ambush3D (el combate de los cofres) tienen que estar en Build Settings. La semilla sale del id de la sala online, así que
los dos jugadores tienen el mismo mapa. El botón **MAPA** enseña lo descubierto hasta el momento.

En cada sala sin jefe hay uno o dos cofres. Cinco de ellos, en salas distintas de las plantas 1 a 3, guardan
las llaves que hacen falta para subir a la planta 4. Los objetos que salen en los demás se definen en
`Scripts/Map/ChestLoot.cs`. Algunos cofres esconden enemigos: el enemigo de cada
mazmorra y su probabilidad están en `Scripts/Map/DungeonCatalog.cs`. La ropa, las armas y las reliquias se guardan en `Jugadores/{uid}/Inventario`
(regla de Firestore en `Docs/Menu-Salas.md`).

Las salas trampa solo tienen una puerta, así que nunca hace falta cruzarlas, y no hay en ellas criaturas ni emboscadas.
Tienen 1 o 2 cofres, que pueden guardar llaves. De la semilla salen cuántas hay en cada planta y de qué tipo es cada una (se pueden repetir):
suelo minado, números, casillas ocultas o criatura dormida. Las reglas están en `Scripts/Traps/RoomTrap.cs` y los valores
para ajustar (daño, porcentajes, minas, ruido) en `TrapRules`. `TrapFloor` dibuja lo que se ve en el suelo y `TrapSleeper`, la criatura dormida.

Por las demás salas sin jefe pasean criaturas (en las ruinas, de 1 a 3 Espectros óseos). Se eligen en `DungeonCatalog`
(`wanderer`, `minWanderers`, `maxWanderers`, vida, daño, altura). `CreatureWalk` calcula en qué casilla está cada una en
cada ronda a partir de la semilla, así que no hay que sincronizarlas: solo las vencidas. Al empezar cada ronda se llama a
`DungeonCreatures.Resolve`, que las mueve una casilla y avisa si alguna ha encontrado al jugador (misma casilla o contigua,
no en diagonal); el combate es en Ambush3D. Su modelo no traía esqueleto: `CreatureRig` se lo pone al cargarlo. Los archivos
están en `Assets/Underveil/CoopBoard/Resources/Criaturas/`. Los jefes de las plantas 1 a 3 usan
el Coloso de dos caras (`floorBoss` en `DungeonCatalog`) y el jefe final, el Archidemonio espinal (`finalBoss`), teñidos con el
color de cada jefe y con las mismas animaciones. Las articulaciones de cada modelo están en `CreatureBody`.

## Firebase
El modo online usa Firebase Auth + Firestore tras el símbolo `FIREBASE_COOP`
(ver `Assets/Underveil/CoopBoard/LEEME.md`). El SDK de Firebase y los ficheros
`google-services.json` / `GoogleService-Info.plist` no están en el repositorio.

## Git LFS
Los binarios (fbx, png...) van por Git LFS: instala `git lfs` antes de clonar.
