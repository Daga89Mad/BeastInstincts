// Assets/Scripts/Firebase/BeastFirestore.cs
//
// Base de datos de Firestore del juego. En Firebase Console la base de datos
// se llama "beastinstincts" (no "(default)"), así que hay que pedirla por su
// nombre: FirebaseFirestore.DefaultInstance apunta a "(default)", que no
// existe, y las lecturas y escrituras se quedan esperando para siempre.

#if BEAST_FIREBASE
using Firebase;
using Firebase.Firestore;

namespace BeastInstincts
{
    public static class BeastFirestore
    {
        /// ID de la base de datos en Firebase Console > Firestore.
        public const string BaseDeDatos = "beastinstincts";

        public static FirebaseFirestore Instancia =>
            FirebaseFirestore.GetInstance(FirebaseApp.DefaultInstance, BaseDeDatos);
    }
}
#endif
