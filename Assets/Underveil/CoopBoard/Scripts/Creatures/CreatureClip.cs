using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Animación de Mixamo ya medida: dónde está la cadera y hacia dónde mira cada hueso en cada fotograma, en metros
    /// y en los ejes de Unity. Se guarda en un .bytes porque Unity 6000.3 se cierra o no carga el FBX del esqueleto suelto.
    ///
    /// Archivo: número de huesos, número de fotogramas y fotogramas por segundo; los nombres de los huesos; y por
    /// fotograma, la posición de la cadera y el giro de cada hueso respecto a la criatura (no a su padre).
    /// </summary>
    public class CreatureClip
    {
        private static readonly Dictionary<string, CreatureClip> Loaded = new Dictionary<string, CreatureClip>();

        private string[] _names;
        private Vector3[] _hips;
        private Quaternion[] _rotations;   // [fotograma * huesos + hueso]
        private float _fps;

        public float Length => (_hips.Length - 1) / _fps;

        /// <summary>null si no existe Resources/{path}.bytes.</summary>
        public static CreatureClip Load(string path)
        {
            if (Loaded.TryGetValue(path, out var clip)) return clip;
            var file = Resources.Load<TextAsset>(path);
            if (file == null) return null;
            clip = Read(file.bytes);
            Loaded[path] = clip;
            return clip;
        }

        internal static CreatureClip Read(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                int bones = r.ReadInt32(), frames = r.ReadInt32();
                var clip = new CreatureClip
                {
                    _fps = r.ReadSingle(),
                    _names = new string[bones],
                    _hips = new Vector3[frames],
                    _rotations = new Quaternion[frames * bones],
                };
                for (int i = 0; i < bones; i++) clip._names[i] = r.ReadString();
                for (int f = 0; f < frames; f++)
                {
                    clip._hips[f] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < bones; i++)
                        clip._rotations[f * bones + i] = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                }
                return clip;
            }
        }

        /// <summary>Posición de un hueso en la animación, o -1 si no lo tiene.</summary>
        public int Bone(string name) => System.Array.IndexOf(_names, name);

        public Vector3 Hips(float time)
        {
            int f = Frame(time, out float t);
            return Vector3.Lerp(_hips[f], _hips[f + 1], t);
        }

        public Quaternion Rotation(int bone, float time)
        {
            int f = Frame(time, out float t), n = _names.Length;
            return Quaternion.Slerp(_rotations[f * n + bone], _rotations[(f + 1) * n + bone], t);
        }

        private int Frame(float time, out float t)
        {
            float at = Mathf.Clamp(time * _fps, 0f, _hips.Length - 1);
            int f = Mathf.Min((int)at, _hips.Length - 2);
            t = at - f;
            return f;
        }
    }
}
