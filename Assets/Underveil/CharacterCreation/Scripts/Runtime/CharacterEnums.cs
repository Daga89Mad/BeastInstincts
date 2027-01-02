namespace Underveil.CharacterCreation
{
    /// <summary>Familias biológicas jugables.</summary>
    public enum BiologicalFamily
    {
        Felidae = 0,
        Canidae = 1,
        Ursidae = 2,
        Mustelidae = 3,
        Hominidae = 4,
        Falconidae = 5
    }

    /// <summary>Huecos de equipamiento compartidos por los modelos de una familia.</summary>
    public enum EquipmentSlot
    {
        Cuerpo = 0,
        // 1 era Cabeza y 2 era Pies: van con los trajes. No reutilizar esos números.
        Armas = 3
    }
}
