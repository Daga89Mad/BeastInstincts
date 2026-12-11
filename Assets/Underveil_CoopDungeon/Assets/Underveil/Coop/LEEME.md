# Underveil · Mazmorra cooperativa (demo)

Juego de mesa por casillas con turnos asíncronos sobre Firebase, sin Photon.

## Probar ya, sin Firebase
1. Copia la carpeta `Assets/Underveil/Coop` dentro del proyecto (requiere TextMeshPro).
2. Menú **Underveil ▸ Coop ▸ Crear escena de mazmorra cooperativa**.
3. Play. Tu ficha es azul; el compañero (rosa) está simulado y tarda unos segundos en jugar.

## Flujo de turno
Dado (abajo dcha.) → casillas verdes alcanzables → tocas una → **Cerrar turno** → esperas a que el compañero cierre → nueva ronda.
Los dos juegan la misma ronda a la vez; la ronda avanza cuando ambos han cerrado.

## Activar Firebase (cuando exista el proyecto)
1. Importa `FirebaseAuth` y `FirebaseFirestore` del SDK de Unity y el `google-services.json` / `GoogleService-Info.plist`.
2. Activa **Authentication ▸ Anónimo**.
3. Player Settings ▸ Scripting Define Symbols: añade `FIREBASE_COOP`.
4. En el objeto `CoopTurnManager` marca **Use Firebase** y pon el mismo **Match Id** en los dos móviles.
5. Publica `firestore.rules`.

## Ajustar el tablero al arte
`Data/DungeonLayout_Demo.asset`: `#` muro, `.` suelo, `A`/`B` salidas, `X` objetivo, `T` tesoro, `H` curación, `S` tienda.
