using UnityEngine;

public class Picos : MonoBehaviour
{
    [SerializeField] private MoverCamaraFinal moverCamaraFinal = null;

    private void Start()
    {
        if (moverCamaraFinal != null)
            moverCamaraFinal.TemblorCambiado += ActualizarEstado;

        ActualizarEstado(moverCamaraFinal != null && moverCamaraFinal.Temblando);
    }

    private void OnDestroy()
    {
        if (moverCamaraFinal != null)
            moverCamaraFinal.TemblorCambiado -= ActualizarEstado;
    }

    private void ActualizarEstado(bool temblando)
    {
        if (enabled && gameObject.activeSelf != temblando)
            gameObject.SetActive(temblando);
    }
}
