using UnityEngine;
using UnityEngine.InputSystem;

public class VehiculoTacticoController : MonoBehaviour
{
    [Header("1. Encendido (Clic en START)")]
    public Camera camaraCabina;
    public Collider botonEncendidoCollider;
    public Transform botonVisual;
    public Transform piezaLlave;
    public Renderer ledEncendido;
    public bool estaEncendido = false;
    public Vector3 rotacionLlaveApagada = new Vector3(-45f, 0f, 0f);

    [Header("2. Palanca de Cambios (Clic o Tecla C)")]
    public Collider palancaCollider;
    public Transform piezaPalanca;
    public int marchaActual = 0; // 0 = P, 1 = R, 2 = N, 3 = D
    public float anguloPasoPalanca = 9f;

    [Header("3. Pedales (Teclas W y S)")]
    public Transform pedalAcelerador;
    public Transform pedalFreno;
    public float anguloPedal = -25f;

    [Header("4. Tablero (Agujas Velocímetro)")]
    public Transform agujaTacometro;
    public Transform agujaSecundaria;
    public Vector3 ejeAguja = new Vector3(0f, 1f, 0f);
    public float anguloInicioAguja = -110f;
    public float anguloFinAguja = 110f;
    public float escalaAgujas = 1.6f;

    [Header("5. Movimiento del Vehículo")]
    public Vector3 direccionAvance = new Vector3(-1f, 0f, 0f);
    public float velocidadMaxima = 65f;
    public float aceleracion = 35f;
    public float velocidadGiro = 45f;

    private float velocidadActual = 0f;
    private float agujaSuavizada = 0f;
    private Rigidbody rb;

    private Vector3 posInicialBoton;
    private Quaternion rotInicialLlave;
    private Quaternion rotInicialPalanca;
    private Quaternion rotInicialAcelerador;
    private Quaternion rotInicialFreno;

    private Vector3 posInicialAguja1;
    private Quaternion rotInicialAguja1;
    private Vector3 pivoteBaseAguja1;

    private Vector3 posInicialAguja2;
    private Quaternion rotInicialAguja2;
    private Vector3 pivoteBaseAguja2;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        if (camaraCabina == null) camaraCabina = Camera.main;

        // Arrancar siempre apagado (LED rojo, llave afuera) y en P (Parking)
        estaEncendido = false;
        marchaActual = 0;

        if (botonVisual != null) posInicialBoton = botonVisual.localPosition;
        if (piezaLlave != null) rotInicialLlave = piezaLlave.localRotation;
        if (piezaPalanca != null) rotInicialPalanca = piezaPalanca.localRotation;
        if (pedalAcelerador != null) rotInicialAcelerador = pedalAcelerador.localRotation;
        if (pedalFreno != null) rotInicialFreno = pedalFreno.localRotation;

        ConfigurarAguja(agujaTacometro, out posInicialAguja1, out rotInicialAguja1, out pivoteBaseAguja1);
        ConfigurarAguja(agujaSecundaria, out posInicialAguja2, out rotInicialAguja2, out pivoteBaseAguja2);

        ActualizarEstadoEncendido();
        ActualizarVisualPalanca();
    }

    void ConfigurarAguja(Transform aguja, out Vector3 posIni, out Quaternion rotIni, out Vector3 pivoteBase)
    {
        posIni = Vector3.zero;
        rotIni = Quaternion.identity;
        pivoteBase = Vector3.zero;
        if (aguja == null) return;

        aguja.localScale *= escalaAgujas;
        posIni = aguja.localPosition;
        rotIni = aguja.localRotation;

        Renderer rend = aguja.GetComponent<Renderer>();
        if (rend != null)
        {
            Vector3 baseMundo = new Vector3(rend.bounds.center.x, rend.bounds.min.y, rend.bounds.center.z);
            pivoteBase = aguja.InverseTransformPoint(baseMundo);
        }
    }

    void Update()
    {
        DetectarClicsYTeclasCambio();
        ControlarPedalesYMovimiento();
        ActualizarAgujas();
    }

    void DetectarClicsYTeclasCambio()
    {
        // Cambiar marcha también con tecla C (P -> R -> N -> D)
        if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
        {
            marchaActual = (marchaActual + 1) % 4;
            ActualizarVisualPalanca();
        }

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        if (camaraCabina == null) return;

        Ray rayo = camaraCabina.ScreenPointToRay(Mouse.current.position.ReadValue());
        RaycastHit[] impactos = Physics.RaycastAll(rayo, 100f);

        foreach (RaycastHit hit in impactos)
        {
            if (botonEncendidoCollider != null && hit.collider == botonEncendidoCollider)
            {
                estaEncendido = !estaEncendido;
                ActualizarEstadoEncendido();
                break;
            }

            if (palancaCollider != null && hit.collider == palancaCollider)
            {
                marchaActual = (marchaActual + 1) % 4;
                ActualizarVisualPalanca();
                break;
            }
        }
    }

    void ActualizarEstadoEncendido()
    {
        if (botonVisual != null)
        {
            botonVisual.localPosition = estaEncendido
                ? posInicialBoton + new Vector3(0f, -0.005f, 0f)
                : posInicialBoton;
        }

        // Invertido: encendida = posición original metida; apagada = girada hacia afuera
        if (piezaLlave != null)
        {
            piezaLlave.localRotation = estaEncendido
                ? rotInicialLlave
                : rotInicialLlave * Quaternion.Euler(rotacionLlaveApagada);
        }

        // Cambiar color base y luz emisiva del LED entre rojo y verde
        if (ledEncendido != null)
        {
            Color colorLed = estaEncendido ? Color.green : Color.red;
            ledEncendido.material.color = colorLed;
            ledEncendido.material.EnableKeyword("_EMISSION");
            ledEncendido.material.SetColor("_EmissionColor", colorLed * 2f);
        }
    }

    void ActualizarVisualPalanca()
    {
        if (piezaPalanca == null) return;

        // 0 = P (arriba), 1 = R, 2 = N, 3 = D (abajo/atrás)
        float angulo = marchaActual * anguloPasoPalanca;
        piezaPalanca.localRotation = rotInicialPalanca * Quaternion.Euler(angulo, 0f, 0f);
    }

    void ControlarPedalesYMovimiento()
    {
        if (Keyboard.current == null) return;

        bool acelerando = Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed;
        bool frenando = Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed;

        float giro = 0f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) giro = -1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) giro = 1f;

        if (pedalAcelerador != null)
        {
            pedalAcelerador.localRotation = acelerando
                ? rotInicialAcelerador * Quaternion.Euler(0f, 0f, anguloPedal)
                : rotInicialAcelerador;
        }

        if (pedalFreno != null)
        {
            pedalFreno.localRotation = frenando
                ? rotInicialFreno * Quaternion.Euler(0f, 0f, anguloPedal)
                : rotInicialFreno;
        }

        // Lógica según marcha: 0=P (bloqueado), 1=R (reversa), 2=N (neutro), 3=D (avance)
        if (estaEncendido && !frenando)
        {
            if (marchaActual == 3 && acelerando) // D: Avanzar
            {
                velocidadActual = Mathf.MoveTowards(velocidadActual, velocidadMaxima, aceleracion * Time.deltaTime);
            }
            else if (marchaActual == 1 && acelerando) // R: Retroceder
            {
                velocidadActual = Mathf.MoveTowards(velocidadActual, -velocidadMaxima * 0.5f, aceleracion * Time.deltaTime);
            }
            else
            {
                // En P o N (o sin acelerar), desacelera suavemente hasta detenerse
                velocidadActual = Mathf.MoveTowards(velocidadActual, 0f, aceleracion * 0.8f * Time.deltaTime);
            }
        }
        else if (frenando)
        {
            velocidadActual = Mathf.MoveTowards(velocidadActual, 0f, aceleracion * 2.2f * Time.deltaTime);
        }
        else
        {
            velocidadActual = Mathf.MoveTowards(velocidadActual, 0f, aceleracion * Time.deltaTime);
        }

        Vector3 avanceMundo = transform.TransformDirection(direccionAvance.normalized) * velocidadActual * Time.deltaTime;
        if (rb != null)
            rb.MovePosition(rb.position + avanceMundo);
        else
            transform.position += avanceMundo;

        if (Mathf.Abs(velocidadActual) > 0.5f)
        {
            float sentidoGiro = (velocidadActual >= 0f) ? 1f : -1f;
            transform.Rotate(Vector3.up * giro * sentidoGiro * velocidadGiro * Time.deltaTime);
        }
    }

    void ActualizarAgujas()
    {
        bool acelerando = Keyboard.current != null && (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed);
        float porcentajeVelocidad = Mathf.Clamp01(Mathf.Abs(velocidadActual) / velocidadMaxima);

        float objetivo = 0f;
        if (estaEncendido)
        {
            // En P o N si aceleras, sube la aguja de revoluciones aunque el carro no avance
            if ((marchaActual == 0 || marchaActual == 2) && acelerando)
                objetivo = 0.55f;
            else
                objetivo = Mathf.Max(0.12f, porcentajeVelocidad);
        }

        agujaSuavizada = Mathf.Lerp(agujaSuavizada, objetivo, Time.deltaTime * 6f);
        float angulo = Mathf.Lerp(anguloInicioAguja, anguloFinAguja, agujaSuavizada);

        RotarAguja(agujaTacometro, posInicialAguja1, rotInicialAguja1, pivoteBaseAguja1, angulo);
        RotarAguja(agujaSecundaria, posInicialAguja2, rotInicialAguja2, pivoteBaseAguja2, angulo);
    }

    void RotarAguja(Transform aguja, Vector3 posIni, Quaternion rotIni, Vector3 pivoteBase, float angulo)
    {
        if (aguja == null) return;

        aguja.localPosition = posIni;
        aguja.localRotation = rotIni;

        Vector3 pivoteMundo = aguja.TransformPoint(pivoteBase);
        Vector3 ejeMundo = aguja.TransformDirection(ejeAguja.normalized);
        aguja.RotateAround(pivoteMundo, ejeMundo, angulo);
    }

    void OnGUI()
    {
        GUIStyle caja = new GUIStyle(GUI.skin.box);
        caja.fontSize = 18;
        caja.alignment = TextAnchor.UpperLeft;
        caja.normal.textColor = Color.white;

        string[] nombresMarcha = { "P (Parking)", "R (Reversa)", "N (Neutro)", "D (Avance)" };
        string estadoMotor = estaEncendido ? "ENCENDIDO" : "APAGADO";
        int kmh = Mathf.RoundToInt(Mathf.Abs(velocidadActual) * 1.8f);

        GUI.Box(new Rect(20, 20, 290, 95),
            $"Motor: {estadoMotor}\n" +
            $"Palanca: {nombresMarcha[marchaActual]}  [Clic o C]\n" +
            $"Velocidad: {kmh} km/h", caja);
    }
}