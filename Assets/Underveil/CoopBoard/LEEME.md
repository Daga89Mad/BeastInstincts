# Underveil · Mazmorra cooperativa 3D (turnos asíncronos con Firebase, sin Photon)

1. Menú **Underveil ▸ Coop Board ▸ Crear escena de mazmorra 3D**.
2. Play. Sales con el último personaje creado en la pantalla de creación; el compañero (simulado) usa uno aleatorio.
3. Dado abajo a la derecha → casillas verdes → toca una → **Cerrar turno** → esperas al compañero.

Controles: arrastrar = mover cámara, pellizco / rueda = zoom.

Mapa editable en `DungeonLayout.asset` (# muro, . suelo, ~ agua, = puente, F brasero, C cajas,
R círculo rúnico, X cristal, T tesoro, H curación, S alquimia, A/B salidas). Luego clic derecho en
DungeonBoard3D ▸ *Reconstruir tablero*. Materiales en `DungeonTheme.asset` (cámbialos por los que quieras).

### Aspecto: laboratorio abandonado
Las salas se construyen al dar a Play; en el editor se ve una vista previa que no se guarda en la escena,
así que los retoques a mano dentro de `_Built` se pierden. Para cambiar el aspecto:
- Materiales PBR (color, relieve, metal): `Resources/Laboratorio/M_Lab*.mat`. Los tintes están en `LabMaterials.cs`.
- Luz ambiente, luz principal y niebla: objeto `Lighting` de cada escena (`SceneLightingRig`).
- Fuerza de los tubos y pilotos sobre la sala: `LightLevel` en `DungeonProps.cs`.
En el mapa, `~` es residuo tóxico, `F` una baliza (un tanque en las salas de jefe) y `R` la plataforma central.

Firebase: SDK Auth + Firestore, auth anónima, símbolo `FIREBASE_COOP`, marcar *Use Firebase* y publicar `firestore.rules`.
