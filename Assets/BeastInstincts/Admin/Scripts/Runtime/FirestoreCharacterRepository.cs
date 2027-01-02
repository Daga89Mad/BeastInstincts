#if BEAST_FIREBASE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;

namespace BeastInstincts.Admin
{
    /// <summary>
    /// Guarda los personajes en Firestore.
    ///
    /// Colección: characters/{id}
    /// { id, nombre, raza, evolucion, fuerza, defensa, ataque, magico, defensaMagica,
    ///   vida, danoEspada, mutageno, dadosAtaque, dadosDefensa, dadosMagia, dadosHabilidad, actualizado }
    ///
    /// Para activarlo: importa FirebaseAuth y FirebaseFirestore del SDK de Unity, deja
    /// google-services.json / GoogleService-Info.plist en Assets y añade BEAST_FIREBASE en
    /// Project Settings ▸ Player ▸ Scripting Define Symbols.
    /// Si no hay sesión iniciada (escena de login) entra de forma anónima.
    /// </summary>
    public class FirestoreCharacterRepository : ICharacterRepository
    {
        private readonly string _collection;
        private FirebaseFirestore _db;

        public FirestoreCharacterRepository(string collection = "characters")
        {
            _collection = collection;
        }

        public string Name => "Firebase (" + _collection + ")";

        private async Task<CollectionReference> Collection()
        {
            if (_db == null)
            {
                var dep = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (dep != DependencyStatus.Available) throw new Exception("Firebase no disponible: " + dep);

                var auth = FirebaseAuth.DefaultInstance;
                if (auth.CurrentUser == null) await auth.SignInAnonymouslyAsync();

                _db = BeastFirestore.Instancia;
            }
            return _db.Collection(_collection);
        }

        public async Task<List<CharacterRecord>> LoadAllAsync()
        {
            var col = await Collection();
            var snapshot = await col.GetSnapshotAsync();
            var result = new List<CharacterRecord>();
            foreach (var doc in snapshot.Documents)
                result.Add(CharacterRecord.FromDictionary(doc.Id, doc.ToDictionary()));
            return result;
        }

        public async Task SaveAsync(CharacterRecord record)
        {
            var col = await Collection();
            await col.Document(record.id).SetAsync(record.ToDictionary());
        }

        public async Task DeleteAsync(string id)
        {
            var col = await Collection();
            await col.Document(id).DeleteAsync();
        }
    }
}
#endif
