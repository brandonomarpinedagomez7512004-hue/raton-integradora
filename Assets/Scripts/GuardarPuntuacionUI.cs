using TMPro;
using UnityEngine;

// Va en el panel donde el jugador escribe su nombre (pantalla de victoria y de Game Over).
// Al activarse el panel muestra el resumen; el botón "Guardar" envía la puntuación
// a Firebase y empieza una partida nueva.
public class GuardarPuntuacionUI : MonoBehaviour
{
    [Tooltip("Marcado en la pantalla de victoria, sin marcar en la de Game Over")]
    public bool gano = false;

    public TMP_InputField campoNombre;
    public TMP_Text textoResumen;

    [Tooltip("El objeto SceneManager de esta escena (el que tiene el evento NewGame)")]
    public GameObject sceneManagerObjeto;

    private bool guardado = false;

    void OnEnable()
    {
        guardado = false;

        if (campoNombre != null)
        {
            campoNombre.text = "";
        }

        FirebaseScoreManager manager = FirebaseScoreManager.Instance;
        if (manager == null)
        {
            if (textoResumen != null)
            {
                textoResumen.text = "Ranking no disponible";
            }
            return;
        }

        manager.PrepararFin(gano);

        if (textoResumen != null)
        {
            textoResumen.text = manager.ResumenTexto();
        }
    }

    // Lo llama el botón Guardar (On Click)
    public void Guardar()
    {
        if (guardado)
        {
            return;
        }
        guardado = true;

        FirebaseScoreManager manager = FirebaseScoreManager.Instance;
        if (manager != null && campoNombre != null)
        {
            manager.GuardarPuntuacion(campoNombre.text);
        }

        if (sceneManagerObjeto != null)
        {
            Unity.VisualScripting.CustomEvent.Trigger(sceneManagerObjeto, "NewGame");
        }
    }
}
