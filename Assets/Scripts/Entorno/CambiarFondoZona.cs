using UnityEngine;

public class CambiarFondoZona : MonoBehaviour
{
    [Header("Arrastra aquí los objetos padres de tus fondos")]
    public GameObject padreExterior; // Arrastra Ext_Bg2
    public GameObject padreCueva;    // Arrastra Int_Bg

    [Header("Configuración de Zona")]
    [Tooltip("Márcalo si el jugador inicia la escena DENTRO de la cueva (ej. Room3).")]
    public bool empezarEnCueva = false;

    [Tooltip("Déjalo desmarcado para la ENTRADA a la cueva. Márcalo para la SALIDA de la cueva.")]
    public bool esSalida = false;

    [SerializeField] private CambiarFondoZona controladorFondo = null;

    [Header("Ajustes")]
    public float velocidadTransicion = 2f;
    public string tagJugador = "Player";

    private SpriteRenderer[] spritesExterior;
    private SpriteRenderer[] spritesCueva;
    private float[] alphasMaximosExterior;
    private float[] alphasMaximosCueva;
    private ParallaxFondo[] parallaxExterior;
    private ParallaxFondo[] parallaxCueva;

    private bool enCueva;
    private float alphaCuevaActual;

    private void Start()
    {
        if (controladorFondo != null)
            return;

        if (padreExterior != null)
        {
            padreExterior.SetActive(true);
            spritesExterior = padreExterior.GetComponentsInChildren<SpriteRenderer>(true);
            parallaxExterior = padreExterior.GetComponentsInChildren<ParallaxFondo>(true);
            alphasMaximosExterior = GuardarAlphasOriginales(spritesExterior);
        }

        if (padreCueva != null)
        {
            padreCueva.SetActive(true);
            spritesCueva = padreCueva.GetComponentsInChildren<SpriteRenderer>(true);
            parallaxCueva = padreCueva.GetComponentsInChildren<ParallaxFondo>(true);
            alphasMaximosCueva = GuardarAlphasOriginales(spritesCueva);
        }

        enCueva = empezarEnCueva;
        alphaCuevaActual = enCueva ? 1f : 0f;
        AplicarFundido();

        // El exterior siempre acompaña la cámara para estar en su sitio al salir
        SetParallaxActivo(parallaxExterior, true);
        SetParallaxActivo(parallaxCueva, enCueva);
    }

    private void Update()
    {
        if (controladorFondo != null)
            return;

        float alphaObjetivo = enCueva ? 1f : 0f;

        if (!Mathf.Approximately(alphaCuevaActual, alphaObjetivo))
        {
            alphaCuevaActual = Mathf.MoveTowards(alphaCuevaActual, alphaObjetivo, velocidadTransicion * Time.deltaTime);

            AplicarFundido();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag(tagJugador))
        {
            NotificarEstado(!esSalida);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag(tagJugador))
        {
            bool salioPorLaDerecha = other.transform.position.x > transform.position.x;

            NotificarEstado(esSalida ? !salioPorLaDerecha : salioPorLaDerecha);
        }
    }

    private void NotificarEstado(bool entrandoACueva)
    {
        CambiarFondoZona controlador = controladorFondo != null ? controladorFondo : this;
        controlador.CambiarEstado(entrandoACueva);
    }

    private void CambiarEstado(bool entrandoACueva)
    {
        if (enCueva == entrandoACueva) return;
        enCueva = entrandoACueva;

        SetParallaxActivo(parallaxCueva, enCueva);
    }

    private void AplicarFundido()
    {
        SetAlphaGrupo(spritesCueva, alphasMaximosCueva, alphaCuevaActual);
        SetAlphaGrupo(spritesExterior, alphasMaximosExterior, 1f - alphaCuevaActual);
    }

    private void SetParallaxActivo(ParallaxFondo[] lista, bool activo)
    {
        if (lista == null) return;

        foreach (ParallaxFondo p in lista)
        {
            if (p != null)
            {
                if (activo) p.ReiniciarPosicionCamara();
                p.enabled = activo;
            }
        }
    }

    private float[] GuardarAlphasOriginales(SpriteRenderer[] sprites)
    {
        if (sprites == null) return null;
        float[] alphas = new float[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
        {
            alphas[i] = sprites[i] != null ? sprites[i].color.a : 1f;
        }
        return alphas;
    }

    private void SetAlphaGrupo(SpriteRenderer[] sprites, float[] alphasMaximos, float multiplicador)
    {
        if (sprites == null || alphasMaximos == null) return;

        for (int i = 0; i < sprites.Length; i++)
        {
            if (sprites[i] != null)
            {
                Color c = sprites[i].color;
                c.a = alphasMaximos[i] * multiplicador;
                sprites[i].color = c;
            }
        }
    }
}
