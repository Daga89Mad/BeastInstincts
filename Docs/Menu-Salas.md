# Menú principal, Equipamiento y salas

Flujo: **Login → MenuPrincipal → (Equipamiento | Partidas → modo → SeleccionEquipo: elegir 3 personajes → crear o entrar en sala → lobby → partida)**.
Todo va contra la base de datos de Firestore `beastinstincts` (`BeastFirestore.Instancia`) y
necesita el símbolo `BEAST_FIREBASE`, igual que el login.

## Crear las escenas

Las escenas ya están en el repositorio y en Build Settings. Para regenerarlas, en Unity: **Tools > Beast Instincts > Crear escenas de menú y salas**. Crea en `Assets/Scenes`:

- `MenuPrincipal.unity`: el menú.
- `Equipamiento.unity`: copia de `CharacterCreation` en modo equipamiento.
- `SeleccionEquipo.unity`: los 3 personajes y la sala.

Además cambia la escena de Login para que vaya a `MenuPrincipal` y deja Build Settings así:
Login, MenuPrincipal, Equipamiento, SeleccionEquipo y después el resto.
Si cambias `CharacterCreation`, vuelve a ejecutar el menú para regenerar `Equipamiento`.

## Menú principal

| Opción | Qué hace |
|---|---|
| Equipamiento | Abre la escena Equipamiento. |
| Partidas | Campaña, Cooperativo, Competitivo y Torneos (deshabilitado, próximamente). Cada modo abre SeleccionEquipo. |
| Ranking, Amigos | Próximamente. |
| Perfil | Alias, tipo de cuenta, nivel, experiencia y oro de `Jugadores/{uid}`. Cerrar sesión. |
| Ajustes | Volumen general y de música (en el dispositivo). Cerrar sesión. |

## Equipamiento

Es la escena de selección de personajes, sin nombre ni CONFIRMAR. Cada personaje es un modelo
base del `CharacterDatabase` (la evolución es una forma del mismo personaje). **VER EVOLUCIÓN** la enseña,
pero no se puede elegir: solo se evoluciona durante un combate. Cada cambio de color o equipamiento se guarda solo un segundo después. El botón **ACTIVO** marca los personajes
que se llevan a las partidas, con un máximo de 3.

Firestore: `Jugadores/{uid}/Personajes/{modelo}`

```
{ modelo, familia, nombre, nivel, evolucionado (siempre false), color,
  equipamiento: { cuerpo, armas }, activo, actualizado }
```

## Salas y SeleccionEquipo

`SeleccionEquipo` primero deja elegir los personajes y después la sala:

- **BUSCAR SALA** abre la ventana de salas: **Crear sala** o **Entrar** en una pública (la lista se actualiza sola cada 10 s). En campaña el botón es **JUGAR**: crea una sala privada y empieza.

- Arriba, el nombre de la sala y **Salir** (te quita de la sala; si se queda vacía se borra y, si
  sales siendo el anfitrión, el anfitrión pasa al siguiente).
- En el centro, tus 3 personajes activos en 3D (si tienes menos de 3 activos se completa con otros).
  **Cambiar** sustituye uno por otro personaje.
- A la derecha, los jugadores de la sala en tiempo real y si están listos.
- **EMPEZAR** guarda tus 3 personajes en la sala y te marca como listo. Mientras estás listo no puedes
  cambiar personajes; **CANCELAR LISTO** lo deshace.
- Cuando la sala está llena y todos están listos, pasa a `en_curso`. En cooperativo se carga
  `CoopDungeon3D` (campo `escenaCooperativo`). Campaña y competitivo todavía no tienen escena.

Cada jugador lleva 3 personajes. Jugadores por sala:

- **Campaña**: 1 jugador (3 personajes). Al pulsarla se crea directamente una sala privada, sin lista pública.
- **Cooperativo**: 2 jugadores (6 personajes).
- **Competitivo**: 2 equipos de 2 jugadores (12 personajes). Quien entra va al equipo con menos jugadores.

Se cambian en `ModoJuegoInfo` (`Assets/Scripts/Salas/Sala.cs`).

Firestore: `Partidas/{salaId}` (misma colección que WarZero)

```
{ nombre, modo: "campania" | "cooperativo" | "competitivo", hostUid, esPrivada: false,
  maxJugadores, estado: "esperando" | "en_curso" | "finalizada", creadoEn, iniciadaEn,
  participantes: [uid...],
  jugadores: [ { uid, alias, listo, equipo (0 = A, 1 = B), personajes: [ {modelo, familia, nombre, evolucionado,
                 color, equipamiento{...}} x3 ] } ] }
```

Entrar, marcarse listo y salir van en transacción, como `seleccionarEjercito` de WarZero, para que
dos jugadores a la vez no se pisen. La lista pública solo usa filtros de igualdad (`modo`, `estado`,
`esPrivada`), así que no hace falta crear índices.

## Tablero cooperativo conectado a la sala

Al pulsar Empezar en el lobby se guardan `SesionPartida.SalaId` y `SesionPartida.Equipo` (los 3
personajes) y se carga la mazmorra. `CoopBoardTurnManager` usa entonces `SalaCoopMatchService`, que
escribe en el mismo documento de la sala; ya no hay compañero simulado.

- Cada jugador lleva sus 3 personajes. En su turno cada personaje tira su dado y se mueve; el botón
  dice "Siguiente personaje" hasta el último, que dice "Cerrar turno".
- La ronda termina cuando los dos jugadores han cerrado su turno. Cada uno puede estar en una sala
  distinta del mapa: al compañero solo se le ve si está en la misma sala, y si no, se avisa de dónde está.
- Quién entra: en la sala de un jefe caben 3 personajes entre todos los jugadores (3 de uno, 2 y 1...). Antes de
  entrar, cada jugador elige con cuáles va, según el sitio que quede; los caídos no se pueden elegir, pero los que caen
  dentro siguen ocupando sitio hasta que su jugador sale. Contra el jefe final cada jugador lleva uno solo. Los que se
  quedan fuera esperan en la puerta y conservan su vida. En las emboscadas de los cofres y contra las criaturas luchan
  todos. Los límites están en `BossRules` (`MaxInRoom`, `MaxPerPlayerInFinal`).
- Combate contra el jefe: lucha quien esté dentro, con los personajes elegidos, y cada uno
  ve su propia pantalla. Quien entra solo pelea solo, sin esperar. Si entran los dos a la vez, pelean
  juntos. En un jefe normal el compañero puede entrar más tarde a ayudar: se une en la ronda siguiente
  a la última cerrada y recibe la vida del jefe y de cada luchador del campo `_estado`. En el jefe
  final no se puede entrar con el combate empezado. Qué jefe es el final se cambia en `BossRules`
  (de momento, provisionalmente, el jefe de la planta 3 del mapa de la partida).
  En cada ronda el jugador elige Atacar, Defender, Huir, Objeto o Rescatar para cada personaje en pie. Todos resuelven
  la ronda igual (misma semilla: id de la sala + jefe). Mientras uno lucha, el otro sigue jugando en
  la mazmorra sin esperarle.
  El botón "Objeto" usa un consumible de la bolsa en lugar de atacar, defender o huir: curar, más
  espadas o escudos o daño por espada hasta el final del combate, daño mágico, aturdir al jefe esa
  ronda, huida segura o levantar al primer aliado K.O. Quien usa un objeto no se defiende esa ronda.
- Si se da Play directamente en la escena de la mazmorra, sin sala, se juega en solitario para
  probar (`simulatePartnerWithoutRoom` en el inspector activa el compañero simulado).

Campos que se añaden a `Partidas/{salaId}` (cada jugador escribe solo los suyos, así que las reglas
de arriba ya los cubren):

```
partida: {
  tablero: {
    <uid>: { escena, x, y, pos: [x0, y0, x1, y1, x2, y2], tiradas: [3, 5, 1],
             lastEndedRound, lastRoll, updatedAt }
  },
  "jefe-<escena>": {
    <uid>: { activo, desdeRonda, luchadores: [0, 2], escena, pos, tiradas: [acción y dados de cada personaje],
             lastEndedRound, ... },
    _estado: "{round, bossHp, fighters: [{id, hp, fled, energy, mutagen, evolved}]}"   // tras la última ronda resuelta
  }
}
salasDescubiertas: ["CoopDungeon3D", ...]   // salas del mapa que ha visto cualquiera de los dos
cofresAbiertos: ["<id de cofre>", ...]     // cofres abiertos por cualquiera; dan las llaves (5 para la planta 4)
criaturasVencidas: ["<id de criatura>", ...]   // criaturas del mapa ya vencidas
puertasResueltas: ["<escena>-<escena>", ...]   // puertas selladas que ya ha desbloqueado cualquiera
trampas: ["<escena>|pisada|<x>,<y>", "<escena>|ruido|<ronda>|<uid>|<ruido>", "<escena>|golpe|<ronda>|<uid>", ...]   // salas trampa: casillas ocultas pisadas, ruido y golpes de la criatura
vidas: { <uid>: { "0": PV, ... } }         // PV de cada personaje fuera del combate: 0 = caído, -1 = todos
bolsas: { <uid>: { "<id de objeto>": cantidad } }   // bolsa de objetos de cada jugador (ChestLoot)
```

La ronda actual es la menor `lastEndedRound` de los dos más uno. `SalaMapaSync` guarda las salas
descubiertas y le dice al mapa en qué sala está el compañero.

## Puertas selladas y minijuegos

- En cada partida hay una puerta sellada por planta (4 en total), elegida al azar: candado ámbar y barras láser. Nunca es la que une
  la sala inicial con el ascensor, así que siempre se puede salir a explorar.
- Un personaje que está en la casilla de la puerta ve el botón **Desbloquear**, antes de tirar el dado o después de
  moverse. No gasta el turno, y si se cierra la ventana se sigue por donde iba (menos en la secuencia de luces).
- Cuando un jugador resuelve el minijuego, la puerta queda abierta para todos y por los dos lados (`puertasResueltas`).
  Si el compañero tenía el minijuego abierto, se le cierra.
- **Números romanos** (`RomanSlideBoard`): 3 filas y 4 columnas con las piezas I a XI y un hueco,
  que se ordenan por columnas (el hueco acaba en la fila 3, columna 4). Las imágenes están en `CoopBoard/Resources/Puzzles/NumerosRomanos`. El desorden y el hueco salen
  de la semilla de la partida y de la puerta, y siempre tienen solución.
- **Secuencia de luces** (`LightSequence`): 6 paneles con su sonido. Se repite el orden en que se encienden: empieza con 3 y suma una
  luz por ronda, hasta la de 7 (5 rondas). Al fallar, o al cerrar la ventana, se vuelve a la ronda 1 con otra secuencia.
- **Mezcla química** (`ChemistryMix`): 6 tubos de 4 partes, 4 llenos con 4 colores mezclados y 2 vacíos. Se toca un tubo y luego otro para
  verter, solo sobre el mismo color o en un tubo vacío. Se puede deshacer y reiniciar. La mezcla inicial siempre tiene solución. Los tubos y los líquidos son
  imágenes renderizadas con materiales físicos, por capas (`CoopBoard/Resources/Puzzles/MezclaQuimica`).
  En la secuencia de luces, cada panel es una imagen apagada y otra encendida encima (`CoopBoard/Resources/Puzzles/SecuenciaLuces`).
- Para añadir otro minijuego: `DoorPuzzle` (qué hay que tocar está en su comentario). El que lleva cada puerta se sortea.

## Salas trampa

Hay 1 o 2 por planta. Los sorteos salen de la semilla de la partida, así que todos los jugadores ven lo mismo. El daño es un
porcentaje de la vida máxima (`TrapRules`). Con 0 PV el personaje cae al suelo, como en un combate. Las casillas de las puertas son seguras.

- **Suelo minado** (20 %). En cada ronda, cada casilla enseña su probabilidad de explotar (10 a 90 %) al cerrar el turno.
- **Números** (10 %). Al caer en una casilla con un número del 2 al 5 hay que tirar el dado y sacar más.
- **Casillas ocultas** (20 %). Una de cada cinco casillas tiene una mina que no se ve. Solo cuenta la casilla en la que se cae:
  explota o enseña cuántas minas hay en las 8 de alrededor. Cerca de la puerta no hay minas.
- **Criatura dormida** (15 %). Duerme junto a un cofre con una barra de ruido de 0 a 100, común a todos. Después del dado de
  movimiento se tira el de ruido: con un 1, 2, 3, 4, 5 o 6, cada casilla que se avanza suma 0, 1, 2, 5, 10 o 15. Se ve antes de elegir
  casilla y se puede no avanzar. Abrir un cofre suma 15, y cada ronda con alguien en la sala, 8. Si al acabar la ronda la barra está
  llena, la criatura golpea a todos los que estén en la sala y vuelve a dormirse con la barra a cero.

## Combate: dados, energía, evolución y caídos

- **Dados.** Cada personaje tiene dados de ataque, defensa, magia y habilidad (`FichaCombate`): 2 de cada
  en el nivel 1 y uno más por nivel (`PersonajeJugador.nivel`; todavía nada lo sube). Atacar lanza los de ataque y
  Defender los de defensa. Magia lanza los suyos. Magia y Habilidad gastan mutágeno. Tope: 8 dados.
- **Mutágeno.** Cada personaje tiene un máximo (`FichaCombate.mutageno`: 100, y 200 evolucionado) y empieza lleno cada combate.
  Recupera 5 por ronda. El equipo puede subir el máximo (`BonusEquipo.mutageno`).
- **Magia.** Es un ataque: los escudos paran las espadas igual, pero cada una quita 1,5 veces más. Gasta 30 (`CombatRules`).
- **Habilidades** (`RaceSkills`). Dos por raza y una común, a elegir una cada vez. Gastan de 70 a 90 y los escudos no las paran. Se tira
  un solo dado: con garras hace su efecto y con una raya falla y gasta la mitad (`CombatRules.SkillFailPercent`). Cada una tiene su coste, su
  fuerza y su acierto (`hitPercent`, 50 % en todas: 3 caras con garras). Quien la usa no ataca ni se defiende esa ronda.
  - Cánidos: Aullido (equipo +8 de daño por espada todo el combate) y Presa (el enemigo no actúa esa ronda).
  - Felinos: Emboscada (100 de daño y esquiva todo esa ronda) y Garras afiladas (+16 de daño por espada suyo todo el combate).
  - Homínidos: Meditación (cura al equipo un 15 % de su vida) y Despertar (levanta a un caído con el 50 %).
  - Úrsidos: Muralla (nadie del equipo recibe daño esa ronda) y Piel de piedra (equipo +1 escudo al defenderse todo el combate).
  - Todas: Instinto salvaje (120 de daño). Mustélidos y falcónidos solo tienen esta.
  - Los dados de habilidad del personaje no se lanzan: la fuerza escrita es con 2, y cada dado más la sube a la mitad.
  - Los dados de magia y de habilidad tienen su propio aspecto (`DiceStyleArt`): cristal morado con runas y piedra con garras verdes.
- **Enemigos.** Jefes de planta 3 dados y 35 de daño por espada; jefe final 5 dados y 28 (`DungeonWorld.Bosses`), criaturas y drones 2 (`DungeonCatalog`).
- **Energía.** Cada dado con espada del enemigo que ataca a un personaje le suma 1, aunque la pare con escudos. Las
  espadas que saca él al atacar no suman. Con 12 (`CombatRules.EnergyToEvolve`) sale el botón Evolucionar.
- **Evolución.** No gasta la acción y dura hasta el final del combate. Usa la ficha del registro evolucionado: un dado
  más de cada tipo y el doble de vida, daño por espada y atributos, escrito como valor fijo. La vida que le quedaba
  conserva la proporción. Los cinco atributos (fuerza, defensa...) aún no intervienen en el combate.
- **Equipamiento.** Cada pieza puede sumar vida, daño por espada, mutágeno o dados a la ficha, en la forma base y en la evolución
  (`BonusEquipo`; el bonus se calcula al leer la ficha y no se guarda). De momento solo suman los trajes: Conejo Mecha
  +20 vida, Túnica Rúnica +1 dado de magia, Centinela +4 daño, Steampunk +1 dado de habilidad, Nómada +10 vida y +1 daño,
  Ninja +1 daño y +1 dado de habilidad. El mismo traje tiene un id por raza, pero el mismo nombre y bonus.
- **Dónde se ajusta.** En la escena de administrador (colección `characters`). Al abrirla, los registros que no
  tenían dados o mutágeno se completan y sus evoluciones pasan a valer el doble que su forma base. Las fichas se copian en la sala
  al pulsar EMPEZAR. Si no se puede leer la colección se usan los valores de `CharacterSeedData`, así que las reglas de
  Firestore tienen que dejar leer `characters` a los jugadores (abajo).
- **Caídos.** Con 0 PV el personaje queda en el suelo, también al volver al tablero, y se salta su turno. En combate lo
  levanta la acción Rescatar; en el tablero, otro personaje propio o del compañero que esté en una casilla contigua (gasta su
  turno). Vuelve con el 25 % de su vida (`CombatRules.RescuePercent`). Si no queda nadie en pie en la partida, el primer
  personaje se levanta solo. Quien acaba en pie recupera toda la vida (`CombatRules.HealSurvivors`).

## Reglas de Firestore

En Firebase Console > Firestore > base de datos `beastinstincts` > Reglas, añade esto a las que ya tienes:

```
    // Valores de los personajes: cualquiera con sesión los lee. Quién los escribe, como lo tengas para el administrador.
    match /characters/{personajeId} {
      allow read: if request.auth != null;
    }

    // Colección de personajes de cada jugador: solo su dueño.
    match /Jugadores/{uid}/Personajes/{personajeId} {
      allow read, write: if request.auth != null && request.auth.uid == uid;
    }

    // Ropa, armas y reliquias encontradas en los cofres: solo su dueño.
    match /Jugadores/{uid}/Inventario/{objetoId} {
      allow read, write: if request.auth != null && request.auth.uid == uid;
    }

    // Salas: cualquiera con sesión las ve. Las crea quien figura como anfitrión,
    // las modifica quien está dentro o quien entra en una sala en espera,
    // y las borra quien está dentro.
    match /Partidas/{salaId} {
      allow read: if request.auth != null;
      allow create: if request.auth != null
                    && request.resource.data.hostUid == request.auth.uid
                    && request.auth.uid in request.resource.data.participantes;
      allow update: if request.auth != null
                    && (request.auth.uid in resource.data.participantes
                        || (resource.data.estado == 'esperando'
                            && request.auth.uid in request.resource.data.participantes));
      allow delete: if request.auth != null && request.auth.uid in resource.data.participantes;
    }
```

## Pendiente

- Salas privadas con código.
- Escenas de juego de campaña y competitivo.
- Si un jugador cierra la app dentro de una sala sin pulsar Salir, se queda en ella. Habrá que
  limpiar salas viejas (por ejemplo con una Cloud Function) como en WarZero.
- Si el primero en llegar al jefe se cansa de esperar, no tiene botón para volver a la mazmorra.
