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

## Firebase
El modo online usa Firebase Auth + Firestore tras el símbolo `FIREBASE_COOP`
(ver `Assets/Underveil/CoopBoard/LEEME.md`). El SDK de Firebase y los ficheros
`google-services.json` / `GoogleService-Info.plist` no están en el repositorio.

## Git LFS
Los binarios (fbx, png...) van por Git LFS: instala `git lfs` antes de clonar.
