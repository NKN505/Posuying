using UnityEngine;

// Que arma lleva el jugador en la mano.
//
// La pistola se lleva siempre. Las demas son objetos del inventario: al elegir su
// hueco del cinturon (1 a 4, la rueda o la cruceta) se saca esa arma, y con
// cualquier otro hueco vuelve la pistola. Asi no hace falta ningun boton nuevo, y
// si se suelta la escopeta o se pierde al caer, se queda con la pistola.
//
// Cada arma dice que objeto es (Weapon.ObjetoInventario). Solo decide el dueno:
// en las copias de otros jugadores las armas de primera persona estan apagadas.
// Va en el prefab del jugador.
[RequireComponent(typeof(Inventory))]
public class CambioArma : MonoBehaviour
{
    [Tooltip("Segundos sin poder disparar al sacar un arma")]
    public float segundosSacar = 0.35f;
    [Tooltip("Desde cuanto mas abajo sube el arma al sacarla (m)")]
    public float bajada = 0.3f;

    private Inventory _inventario;
    private NetworkPlayer _red;
    private Weapon[] _armas;
    private Transform _soporte;
    private Weapon _enMano;
    private bool[] _tenia;

    void Awake()
    {
        _inventario = GetComponent<Inventory>();
        _red = GetComponent<NetworkPlayer>();
        _armas = GetComponentsInChildren<Weapon>(true);
        _tenia = new bool[_armas.Length];
        _soporte = transform.Find("Main Camera/Weapon Holder");

        // Encenderlas un momento, con las manos aun en su sitio: el arma mide ahi
        // donde esta la cadera, y si se midiera a media animacion apuntaria torcida.
        foreach (var arma in _armas)
        {
            if (arma.gameObject.activeSelf) continue;
            arma.gameObject.SetActive(true);
            arma.gameObject.SetActive(false);
        }
        foreach (var arma in _armas) if (arma.gameObject.activeSelf) _enMano = arma;
    }

    void Update()
    {
        if (_red == null || !_red.IsSpawned || !_red.IsOwner) return;

        ElegirLaNueva();

        ItemData elegido = _inventario.GetItemAt(_inventario.SelectedIndex);
        Weapon quiero = null, porDefecto = null;
        foreach (var arma in _armas)
        {
            if (arma.ObjetoInventario == null) porDefecto = arma;
            else if (arma.ObjetoInventario == elegido) quiero = arma;
        }
        if (quiero == null) quiero = porDefecto;
        if (quiero == null) return;

        // Todas las demas, apagadas (PlayerVisual enciende la pistola al cambiar de dueno)
        foreach (var arma in _armas)
            if (arma != quiero && arma.gameObject.activeSelf) arma.gameObject.SetActive(false);
        if (quiero == _enMano) return;

        quiero.gameObject.SetActive(true);
        quiero.Sacar(segundosSacar);
        _enMano = quiero;

        // Sube desde abajo: el propio Weapon devuelve el soporte a su sitio
        if (_soporte != null) _soporte.localPosition += Vector3.down * bajada;
        ManosQuietas(quiero.GetArmsAnimator());
    }

    // Al coger un arma del suelo pasa a la mano, si ha caido en el cinturon
    private void ElegirLaNueva()
    {
        for (int i = 0; i < _armas.Length; i++)
        {
            if (_armas[i].ObjetoInventario == null) continue;
            int hueco = -1;
            for (int h = 0; h < _inventario.SlotCount && hueco < 0; h++)
                if (_inventario.GetItemAt(h) == _armas[i].ObjetoInventario) hueco = h;

            bool tiene = hueco >= 0;
            if (tiene && !_tenia[i] && _inventario.IsHotbarSlot(hueco)) _inventario.SelectSlot(hueco);
            _tenia[i] = tiene;
        }
    }

    // Que no sigan con la recarga del arma anterior
    private static void ManosQuietas(Animator manos)
    {
        int reposo = Animator.StringToHash("Fp_Pistol_Idle");
        if (manos != null && manos.isActiveAndEnabled && manos.HasState(0, reposo)) manos.Play(reposo, 0, 0f);
    }
}
