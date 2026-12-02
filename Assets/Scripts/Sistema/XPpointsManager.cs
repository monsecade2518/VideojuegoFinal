using UnityEngine;
using UnityEngine.SceneManagement;

public class XPpointsManager : MonoBehaviour
{
    public static XPpointsManager Instance { get; private set; }

    [SerializeField] private Texture2D iconoXP;


    public int puntosActuales = 0;
    private int puntosInicioRoom = 0;
    private string nombreRoomActual = "";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
    }

    private void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        if (escena.name != nombreRoomActual)
        {
            // Entraste a un room nuevo: guardamos el checkpoint de puntos
            nombreRoomActual = escena.name;
            puntosInicioRoom = puntosActuales;
            Debug.Log("Nuevo room: " + nombreRoomActual + ". Puntos guardados: " + puntosInicioRoom);
        }
        else
        {
            // Se recargó el mismo room (el jugador murió): restauramos los puntos
            puntosActuales = puntosInicioRoom;
            Debug.Log("Room reiniciado. Puntos restaurados a: " + puntosActuales);
        }
    }

    public void SumarPuntos(int cantidad)
    {
        puntosActuales += cantidad;
        Debug.Log("Puntos acumulados: " + puntosActuales);
    }

    public bool AlcanzoMeta(int puntosNecesarios)
    {
        //Debug.Log("Puntos actuales: " + puntosActuales + ", Puntos necesarios: " + puntosNecesarios);
        return puntosActuales >= puntosNecesarios;
    }

    // Llama a este método solo al empezar una partida nueva desde el Menú Principal
    public void ReiniciarPartidaCompleta()
    {
        puntosActuales = 0;
        puntosInicioRoom = 0;
        nombreRoomActual = "";
    }

     
private void OnGUI()
{
    // Escala proporcional respecto a Full HD
    float escala = Screen.height / 1080f;

    GUIStyle estilo = new GUIStyle(GUI.skin.label);
    estilo.fontSize = Mathf.RoundToInt(60 * escala);
    estilo.normal.textColor = Color.white;
    estilo.fontStyle = FontStyle.Bold;

    // Tamaño y posición del icono
    float tamanoIcono = 80 * escala;
    float margenIzquierdo = 30 * escala;
    float margenSuperior = 120 * escala;

    if (iconoXP != null)
    {
        GUI.DrawTexture(
            new Rect(
                margenIzquierdo,
                margenSuperior,
                tamanoIcono,
                tamanoIcono
            ),
            iconoXP,
            ScaleMode.ScaleToFit
        );
    }

    // Posición del contador
    GUI.Label(
        new Rect(
            margenIzquierdo + tamanoIcono + (15 * escala),
            margenSuperior,
            150 * escala,
            60 * escala
        ),
        puntosActuales.ToString(),
        estilo
    );
}


}