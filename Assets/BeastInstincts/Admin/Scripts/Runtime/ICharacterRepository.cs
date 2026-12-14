using System.Collections.Generic;
using System.Threading.Tasks;

namespace BeastInstincts.Admin
{
    /// <summary>Almacén de los atributos de personaje (local o Firebase).</summary>
    public interface ICharacterRepository
    {
        /// <summary>Nombre legible del almacén, para mostrarlo en la UI.</summary>
        string Name { get; }

        Task<List<CharacterRecord>> LoadAllAsync();
        Task SaveAsync(CharacterRecord record);
        Task DeleteAsync(string id);
    }
}
