// Assets/Scripts/Salas/VentanaSalas.cs
//
// Ventana de salas de un modo: "Crear sala" o "Entrar" en una pública
// (la lista se refresca sola cada 10 s). Al crear o entrar llama a
// alEntrar(salaId). La usa SeleccionEquipo después de elegir los personajes.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static BeastInstincts.UI.BeastUI;
using Aviso = BeastInstincts.UI.Aviso;

namespace BeastInstincts.Salas
{
    public class VentanaSalas : MonoBehaviour
    {
        GameObject _raiz, _cargando;
        Text _titulo, _estado;
        InputField _nombre;
        RectTransform _lista;
        Aviso _aviso;
        ModoJuego _modo;
        Action<string> _alEntrar;
        bool _ocupado;
        float _refrescarEn;

        public bool Abierta => _raiz != null && _raiz.activeSelf;
        public bool Ocupada => _ocupado;

        public static VentanaSalas Crear(Transform lienzo, Aviso aviso)
        {
            var col = Ventana("VentanaSalas", lienzo, new Vector2(1500, 960), out var raiz);
            var v = raiz.AddComponent<VentanaSalas>();
            v._raiz = raiz;
            v._aviso = aviso;

            v._titulo = Texto("Titulo", col, "", 52, Dorado, TextAnchor.MiddleCenter, true);
            Alto(v._titulo.gameObject, 80);

            var crear = Fila("Crear", col, 20);
            Alto(crear.gameObject, 110);
            v._nombre = CampoTexto("NombreSala", crear, "Nombre de la sala (opcional)");
            v._nombre.characterLimit = 24;
            Flexible(v._nombre.gameObject);
            var bCrear = Boton("CrearSala", crear, "CREAR SALA", Primario, Color.white, 38, v.CrearSala);
            Ancho(bCrear.gameObject, 400);

            var cab = Fila("Cabecera", col, 20);
            Alto(cab.gameObject, 80);
            var ts = Texto("Publicas", cab, "SALAS PÚBLICAS", 34, Dorado, TextAnchor.MiddleLeft, true);
            Flexible(ts.gameObject);
            var bRef = Boton("Refrescar", cab, "Actualizar", BotonGris, TextoCol, 30, v.Refrescar);
            Ancho(bRef.gameObject, 260);

            v._lista = ListaScroll("Lista", col, out var marco);
            Flexible(marco.gameObject, 1, 1);
            v._estado = Texto("Estado", v._lista, "", 32, Gris);
            Alto(v._estado.gameObject, 80);

            var volver = Boton("Volver", col, "VOLVER", BotonGris, TextoCol, 36, v.Cerrar);
            Alto(volver.gameObject, 100);

            var velo = Imagen("Cargando", raiz.transform, Velo);
            Estirar(velo.rectTransform);
            Estirar(Texto("Texto", velo.transform, "Cargando...", 48, TextoCol).rectTransform);
            v._cargando = velo.gameObject;
            v._cargando.SetActive(false);

            raiz.SetActive(false);
            return v;
        }

        public void Abrir(ModoJuego modo, Action<string> alEntrar)
        {
            _modo = modo;
            _alEntrar = alEntrar;
            _titulo.text = ModoJuegoInfo.Nombre(modo).ToUpperInvariant() + "  ·  " + ModoJuegoInfo.Descripcion(modo);
            _raiz.transform.SetAsLastSibling();
            _raiz.SetActive(true);
            _refrescarEn = 0;
        }

        public void Cerrar() { if (!_ocupado) _raiz.SetActive(false); }

        void Update()
        {
            if (!_ocupado && Time.unscaledTime > _refrescarEn) Refrescar();
        }

        async void Refrescar()
        {
            if (_ocupado) return;
            _ocupado = true;
            _refrescarEn = Time.unscaledTime + 10f;
            var modo = _modo;
            if (_lista.childCount <= 1) _estado.text = "Buscando salas...";
            try
            {
                var salas = await SalasService.SalasPublicasAsync(modo);
                if (this == null || modo != _modo) return;
                Pintar(salas);
            }
            catch (Exception e)
            {
                if (this == null) return;
                _estado.gameObject.SetActive(true);
                _estado.text = Tareas.Mensaje(e);
            }
            finally { _ocupado = false; }
        }

        void Pintar(List<Sala> salas)
        {
            for (int i = _lista.childCount - 1; i >= 0; i--)
            {
                var hijo = _lista.GetChild(i);
                if (hijo != _estado.transform) Destroy(hijo.gameObject);
            }
            _estado.text = salas.Count == 0 ? "No hay salas públicas. ¡Crea una!" : "";
            _estado.gameObject.SetActive(salas.Count == 0);

            foreach (var s in salas)
            {
                var sala = s;
                var fila = Fila("Sala", _lista, 20);
                fila.gameObject.AddComponent<Image>().color = Campo;
                fila.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(28, 16, 10, 10);
                Alto(fila.gameObject, 110);

                var anfitrion = sala.Jugador(sala.hostUid)?.alias ?? "";
                var nombre = Texto("Nombre", fila, $"{sala.nombre}\n<size=26><color=#9E9E9E>Anfitrión: {anfitrion}</color></size>",
                                   34, TextoCol, TextAnchor.MiddleLeft, true);
                nombre.supportRichText = true;
                Flexible(nombre.gameObject);
                var plazas = Texto("Plazas", fila, $"{sala.jugadores.Count}/{sala.maxJugadores}", 36, Dorado);
                Ancho(plazas.gameObject, 140);
                var entrar = Boton("Entrar", fila, "ENTRAR", Verde, Color.white, 34, () => Entrar(sala.id));
                Ancho(entrar.gameObject, 240);
            }
        }

        async void CrearSala()
        {
            if (_ocupado) return;
            _ocupado = true;
            _cargando.SetActive(true);
            try
            {
                var id = await SalasService.CrearSalaAsync(_modo, _nombre.text);
                if (this == null) return;
                _raiz.SetActive(false);
                _alEntrar?.Invoke(id);
            }
            catch (Exception e) { if (this != null) _aviso.Mostrar(Tareas.Mensaje(e), 5f, true); }
            finally { _ocupado = false; if (this != null) _cargando.SetActive(false); }
        }

        async void Entrar(string salaId)
        {
            if (_ocupado) return;
            _ocupado = true;
            _cargando.SetActive(true);
            try
            {
                await SalasService.UnirseAsync(salaId);
                if (this == null) return;
                _raiz.SetActive(false);
                _alEntrar?.Invoke(salaId);
            }
            catch (Exception e)
            {
                if (this == null) return;
                _aviso.Mostrar(Tareas.Mensaje(e), 5f, true);
                _refrescarEn = 0;
            }
            finally { _ocupado = false; if (this != null) _cargando.SetActive(false); }
        }
    }
}
