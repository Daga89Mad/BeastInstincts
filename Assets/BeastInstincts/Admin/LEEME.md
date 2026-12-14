# Administrador de personajes

Escena `Scenes/CharacterAdmin.unity` para crear, editar, guardar y borrar los atributos
genéricos que llevan todos los personajes:

| Campo | Tipo | Rango |
|---|---|---|
| nombre | texto | máx. 40 caracteres |
| raza | Felidae, Canidae, Ursidae, Mustelidae, Hominidae, Falconidae | igual que `BiologicalFamily` |
| evolucion | entero (0 = forma base) | 0 a 5 |
| fuerza, defensa, ataque, magico, defensaMagica | entero | 0 a 999 |

## Uso

1. Abre `Assets/BeastInstincts/Admin/Scenes/CharacterAdmin.unity` y pulsa Play
   (o usa el menú **BeastInstincts ▸ Administrador ▸ Generar escena** para regenerarla).
2. Toca un personaje de la lista para editarlo, o **Nuevo** para crear uno.
3. **Guardar** escribe en el almacén; **Eliminar** pide una segunda pulsación.

La primera vez, si el almacén está vacío, se cargan los siete personajes actuales
(Ronin Pup, Ronin Shiba, Ronin Whiskers y su evolución, Monje Errante, Simio Centinela,
Gentle Grizzly) con valores orientativos. Se desactiva con `seedIfEmpty` en el inspector.

## Dónde se guarda

- **Sin Firebase (por defecto):** `Application.persistentDataPath/characters.json`
  (menú **BeastInstincts ▸ Administrador ▸ Abrir carpeta de datos locales**).
- **Con Firebase:** importa FirebaseAuth y FirebaseFirestore, coloca
  `google-services.json` / `GoogleService-Info.plist` en `Assets/` y añade
  `BEAST_FIREBASE` en *Project Settings ▸ Player ▸ Scripting Define Symbols*.
  Los datos van a la colección `characters/{id}`. Si no hay sesión, entra de forma anónima.

Reglas de Firestore recomendadas (solo admins escriben; ajusta el UID):

```
match /characters/{id} {
  allow read: if request.auth != null;
  allow write: if request.auth != null && request.auth.uid in ['UID_DEL_ADMIN'];
}
```

## Leer los atributos desde el juego

```csharp
ICharacterRepository repo = new LocalJsonCharacterRepository(); // o FirestoreCharacterRepository
List<CharacterRecord> todos = await repo.LoadAllAsync();
```
