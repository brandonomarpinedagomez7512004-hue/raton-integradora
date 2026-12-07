using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using UnityEngine;
using UnityEngine.SceneManagement;

// Cronómetro + puntaje + envío del ranking a Firebase.
// Vive en un objeto "FirebaseManager" que sobrevive entre escenas.
public class FirebaseScoreManager : MonoBehaviour
{
    public static FirebaseScoreManager Instance { get; private set; }

    private const string DatabaseUrl =
        "https://operacion-quesito-default-rtdb.firebaseio.com/";

    [Header("Puntaje")]
    public int puntosPorMoneda = 10;
    public int bonusNivelCompleto = 500;
    public int bonusPorVida = 100;
    public float segundosParaBonusTiempo = 300f;
    public int puntosPorSegundoAhorrado = 1;

    [Header("Progreso (posición X de la meta de cada nivel)")]
    public float finNivel1X = 150f;
    public float finNivel2X = 150f;

    private FirebaseAuth auth;
    private FirebaseDatabase database;
    private bool firebaseReady = false;
    private bool scoreSent = false;

    // Cronómetro
    private float tiempoPartida = 0f;
    private bool contando = false;

    // Resultado de la partida terminada
    private bool finListo = false;
    private bool finGano = false;
    private int finMonedas = 0;
    private int finVidas = 0;
    private float finTiempo = 0f;
    private int finProgreso = 0;
    private int finPuntaje = 0;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        if (Instance == this)
        {
            InitializeFirebase();
        }
    }

    void Update()
    {
        if (contando)
        {
            tiempoPartida += Time.deltaTime;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            contando = false;
            tiempoPartida = 0f;
            scoreSent = false;
            finListo = false;
        }
        else if (scene.name == "Nivel1")
        {
            tiempoPartida = 0f;
            contando = true;
            scoreSent = false;
            finListo = false;
        }
        else if (scene.name == "Nivel 2")
        {
            contando = true;
        }
    }

    public void InitializeFirebase()
    {
        FirebaseApp.CheckAndFixDependenciesAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.Result == DependencyStatus.Available)
                {
                    FirebaseApp app = FirebaseApp.DefaultInstance;
                    database = FirebaseDatabase.GetInstance(app, DatabaseUrl);
                    auth = FirebaseAuth.DefaultInstance;

                    auth.SignInAnonymouslyAsync()
                        .ContinueWithOnMainThread(authTask =>
                        {
                            if (authTask.IsFaulted || authTask.IsCanceled)
                            {
                                Debug.LogError(
                                    "Error de autenticación: " + authTask.Exception);
                                return;
                            }

                            firebaseReady = true;
                            Debug.Log("Conexión con Firebase exitosa");
                        });
                }
                else
                {
                    Debug.LogError(
                        "Error en dependencias de Firebase: " + task.Result);
                }
            });
    }

    // Se llama cuando aparece la pantalla de victoria o de Game Over.
    // Detiene el cronómetro y calcula puntaje y progreso.
    public void PrepararFin(bool gano)
    {
        contando = false;
        finGano = gano;
        finMonedas = LeerEntero("coinAmount");
        finVidas = LeerEntero("lives");
        finTiempo = tiempoPartida;
        finProgreso = CalcularProgreso(gano);
        finPuntaje = CalcularPuntaje(gano);
        finListo = true;
    }

    public string ResumenTexto()
    {
        int total = Mathf.FloorToInt(finTiempo);
        int minutos = total / 60;
        int segundos = total % 60;
        return "Puntaje: " + finPuntaje +
               "\nTiempo: " + minutos.ToString("00") + ":" + segundos.ToString("00") +
               "\nProgreso: " + finProgreso + "%";
    }

    public void GuardarPuntuacion(string nombre)
    {
        if (!finListo)
        {
            Debug.LogWarning("La partida todavía no terminó");
            return;
        }
        SaveScore(nombre, finPuntaje, finTiempo, finProgreso);
    }

    private int CalcularPuntaje(bool gano)
    {
        int puntos = finMonedas * puntosPorMoneda;
        if (gano)
        {
            puntos += bonusNivelCompleto;
            puntos += finVidas * bonusPorVida;
            float ahorrado = Mathf.Max(0f, segundosParaBonusTiempo - finTiempo);
            puntos += Mathf.FloorToInt(ahorrado) * puntosPorSegundoAhorrado;
        }
        return Mathf.Max(0, puntos);
    }

    private int CalcularProgreso(bool gano)
    {
        if (gano)
        {
            return 100;
        }

        GameObject jugador = GameObject.Find("Player");
        float x = jugador != null ? jugador.transform.position.x : 0f;

        if (SceneManager.GetActiveScene().name == "Nivel 2")
        {
            float avance = Mathf.Clamp01(x / Mathf.Max(1f, finNivel2X));
            return Mathf.Min(99, 50 + Mathf.RoundToInt(avance * 50f));
        }

        float avance1 = Mathf.Clamp01(x / Mathf.Max(1f, finNivel1X));
        return Mathf.RoundToInt(avance1 * 50f);
    }

    private static int LeerEntero(string nombre)
    {
        try
        {
            var variables = Unity.VisualScripting.Variables.Application;
            if (variables.IsDefined(nombre))
            {
                return Convert.ToInt32(variables.Get(nombre));
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("No se pudo leer " + nombre + ": " + e.Message);
        }
        return 0;
    }

    public void SaveScore(string nombre, int totalCoin, float tiempo, int progreso)
    {
        if (!firebaseReady)
        {
            Debug.LogWarning("Firebase todavía no está listo");
            return;
        }

        if (scoreSent)
        {
            Debug.LogWarning("Esta puntuación ya fue enviada");
            return;
        }

        string limpio = string.IsNullOrWhiteSpace(nombre) ? "Jugador" : nombre.Trim();
        if (limpio.Length > 15)
        {
            limpio = limpio.Substring(0, 15);
        }

        totalCoin = Mathf.Max(0, totalCoin);
        tiempo = Mathf.Max(0f, tiempo);
        progreso = Mathf.Clamp(progreso, 0, 100);

        scoreSent = true;

        DatabaseReference scoreRef = database.GetReference("puntuaciones").Push();

        Dictionary<string, object> datos = new Dictionary<string, object>();
        datos["nombre"] = limpio;
        datos["totalCoin"] = totalCoin;
        datos["tiempo"] = Math.Round(tiempo, 2);
        datos["progreso"] = progreso;
        datos["jugadorId"] = auth.CurrentUser.UserId;
        datos["fechaUtc"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        scoreRef.SetValueAsync(datos)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    scoreSent = false;
                    Debug.LogError("Error al guardar puntuación: " + task.Exception);
                }
                else
                {
                    Debug.Log("Puntuación guardada: " + limpio + " - " + totalCoin);
                }
            });
    }
}
