using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Underveil.CoopBoard
{
    /// <summary>Secuencia de luces (reglas en LightSequence): 6 paneles de colores en 2 filas de 3, cada uno con su sonido.</summary>
    public class LightSequencePuzzle : DoorPuzzle
    {
        private const float PanelSize = 300f, Gap = 24f, Bar = 84f;
        private const float LightOn = 0.45f, LightOff = 0.18f, Tapped = 0.22f, Pause = 0.8f;
        private const int SampleRate = 44100;

        private static readonly Color[] Colors =
        {
            new Color(1f, 0.25f, 0.25f), new Color(1f, 0.8f, 0.15f), new Color(0.3f, 1f, 0.4f),
            new Color(0.2f, 0.75f, 1f), new Color(0.65f, 0.35f, 1f), new Color(1f, 0.45f, 0.85f),
        };
        // Notas que suenan bien en cualquier orden (pentatónica de do)
        private static readonly float[] Notes = { 261.6f, 293.7f, 329.6f, 392f, 440f, 523.3f };

        private static readonly Color Green = new Color(0.35f, 1f, 0.55f);
        private static readonly Color Red = new Color(1f, 0.3f, 0.3f);
        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);

        private readonly Image[] _panels = new Image[LightSequence.Panels];
        private readonly float[] _glow = new float[LightSequence.Panels];   // segundos que le quedan encendido
        private readonly AudioClip[] _sounds = new AudioClip[LightSequence.Panels];
        private readonly Image[] _rounds = new Image[LightSequence.Rounds];
        private AudioClip _wrong;
        private AudioSource _audio;
        private TMP_Text _status;
        private LightSequence _game;
        private Action _onSolved;
        private bool _playing;   // le toca al jugador

        public override void Build(RectTransform area, SealedDoor door, Action onSolved)
        {
            _game = door.progress as LightSequence;
            if (_game == null) door.progress = _game = new LightSequence(door.seed);
            else _game.Restart();   // al volver a abrir se empieza de cero: si no, cerrar serviría para ver otra vez la secuencia
            _onSolved = onSolved;

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _wrong = Tone("Error", 110f, 0.5f);

            var top = new Vector2(0, 1);
            _status = UiKit.Label(area, "Status", "", 36, TextAlignmentOptions.Left, Dim, FontStyles.Bold);
            UiKit.Offsets(_status.rectTransform, top, top, new Vector2(6, -64), new Vector2(690, 0));
            for (int i = 0; i < _rounds.Length; i++)
            {
                var dot = UiKit.Panel(area, "Round" + i, Color.white);
                float x = -(_rounds.Length - i) * 52f;
                UiKit.Offsets(dot, Vector2.one, Vector2.one, new Vector2(x, -50), new Vector2(x + 36, -14));
                _rounds[i] = UiKit.RoundImg(dot, UiKit.Pill);
                _rounds[i].raycastTarget = false;
            }

            for (int i = 0; i < _panels.Length; i++)
            {
                int panel = i;
                float x = i % 3 * (PanelSize + Gap) + 6, y = -Bar - i / 3 * (PanelSize + Gap);
                var rt = UiKit.Panel(area, "Panel" + i, Color.black);
                UiKit.Offsets(rt, top, top, new Vector2(x, y - PanelSize), new Vector2(x + PanelSize, y));
                _panels[i] = UiKit.RoundImg(rt, UiKit.Round);
                PuzzleTap.Add(rt.gameObject, () => Press(panel));
                _sounds[i] = Tone("Panel" + i, Notes[i], 0.45f);
            }
            StartCoroutine(Show(Pause));
        }

        /// <summary>Enseña la secuencia de la ronda y le da el turno al jugador.</summary>
        private IEnumerator Show(float wait)
        {
            _playing = false;
            for (int i = 0; i < _rounds.Length; i++) _rounds[i].color = i < _game.Round ? Green : new Color(1, 1, 1, 0.18f);
            yield return new WaitForSecondsRealtime(wait);
            Say("MIRA…", Dim);
            yield return new WaitForSecondsRealtime(0.3f);
            foreach (int panel in _game.Steps)
            {
                Light(panel, LightOn);
                yield return new WaitForSecondsRealtime(LightOn + LightOff);
            }
            Say("TU TURNO", Color.white);
            _playing = true;
        }

        private void Press(int panel)
        {
            if (!_playing) return;
            var result = _game.Press(panel);
            if (result == LightSequence.Result.Wrong)
            {
                Say("FALLO: DESDE EL PRINCIPIO", Red);
                _audio.PlayOneShot(_wrong);
                StartCoroutine(Show(Pause * 2f));
                return;
            }
            Light(panel, Tapped);
            if (result == LightSequence.Result.RoundDone)
            {
                Say("¡BIEN!", Green);
                StartCoroutine(Show(Pause));
            }
            else if (result == LightSequence.Result.Solved)
            {
                _playing = false;
                Say("", Green);
                foreach (var dot in _rounds) dot.color = Green;
                _onSolved();
            }
        }

        private void Say(string text, Color color) { _status.text = text; _status.color = color; }

        private void Light(int panel, float seconds)
        {
            _glow[panel] = seconds;
            _audio.PlayOneShot(_sounds[panel]);
        }

        private void Update()
        {
            for (int i = 0; i < _panels.Length; i++)
            {
                if (_panels[i] == null) return;   // todavía no se ha dibujado
                _glow[i] -= Time.unscaledDeltaTime;
                _panels[i].color = _glow[i] > 0 ? Color.Lerp(Colors[i], Color.white, 0.25f) : Color.Lerp(Color.black, Colors[i], 0.25f);
            }
        }

        /// <summary>Tono corto que se apaga poco a poco, generado por código.</summary>
        private static AudioClip Tone(string name, float frequency, float seconds)
        {
            var data = new float[(int)(SampleRate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / SampleRate, w = 2f * Mathf.PI * frequency * t;
                float volume = Mathf.Min(1f, t * 100f) * (1f - (float)i / data.Length);
                data[i] = (Mathf.Sin(w) + 0.3f * Mathf.Sin(2f * w)) * 0.35f * volume;
            }
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            foreach (var s in _sounds) if (s != null) Destroy(s);
            if (_wrong != null) Destroy(_wrong);
        }
    }
}
