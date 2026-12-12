# Escena de Login con Firebase

Versión Unity de la pantalla de login de WarZero (`lib/views/loginBody.dart` + `FirebaseCrudService`).

## Qué incluye

- Correo y contraseña, con botón Ver/Ocultar.
- "¿Olvidaste tu contraseña?": diálogo que envía el enlace de recuperación (no revela si el correo existe).
- "Recuérdame": guarda el correo y, si la sesión de Firebase sigue viva, entra directamente.
- "¿Nuevo usuario? Regístrate": alias (mín. 3 caracteres), correo, contraseña y confirmar.
- "Jugar como invitado": usuario anónimo. Si luego se registra, la cuenta se vincula y conserva el progreso.
- Mismos mensajes de error que WarZero.
- Perfil en Firestore `Jugadores/{uid}`: alias, invitado, nivel, experiencia, dinero, imagenPerfil, fechaRegistro.

## Ficheros

- `Assets/Scripts/Auth/FirebaseAuthService.cs`: login, registro, invitado, recuperar contraseña.
- `Assets/Scripts/Auth/LoginScreen.cs`: la interfaz (se construye por código).
- `Assets/Scripts/Auth/SafeArea.cs`: respeta el notch en móviles.
- `Assets/Editor/LoginSceneBuilder.cs`: crea la escena.
- `Assets/google-services.json` y `Assets/GoogleService-Info.plist`: configuración del proyecto `dungeon-beast-instincts`.

## Puesta en marcha

1. Descarga el Firebase Unity SDK (https://firebase.google.com/download/unity) e importa
   `FirebaseAuth.unitypackage` y `FirebaseFirestore.unitypackage`
   (Assets > Import Package > Custom Package).
   Después añade el símbolo `BEAST_FIREBASE` en Project Settings > Player > Scripting Define Symbols
   (Android e iOS). Es el mismo que usa el administrador de personajes; sin él, la pantalla
   se ve pero avisa de que Firebase no está activado.
2. En Firebase Console > Authentication > Método de inicio de sesión, activa **Correo electrónico/contraseña** y **Anónimo**.
3. En Firestore, reglas mínimas para el perfil:
   ```
   match /Jugadores/{uid} {
     allow read, write: if request.auth != null && request.auth.uid == uid;
   }
   ```
4. En Unity: **Tools > Beast Instincts > Crear escena de Login**. Crea `Assets/Scenes/Login.unity`
   y la pone la primera en Build Settings, delante de `CharacterCreation`.
5. Opcional: pon el logo en `Assets/Resources/logo.png` (tipo Sprite) o asígnalo en el componente `LoginScreen`.
   La escena a la que se va tras entrar se cambia en el campo `escenaSiguiente`.
