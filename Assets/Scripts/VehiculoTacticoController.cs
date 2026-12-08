using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class VehiculoTacticoController : MonoBehaviour
{
    [Header("1. Secuencia Encendido (1. Llave -> 2. Tapa -> 3. Botón START)")]
    public Camera camaraCabina;
    public Collider llaveCollider;
    public Transform piezaLlave;
    public Vector3 rotacionLlaveAfuera = new Vector3(-45f, 0f, 0f);

    [Space(5)]
    public Collider tapaCollider;
    public Transform piezaTapa;
    public Vector3 rotacionTapaAbierta = new Vector3(-95f, 0f, 0f);

    [Space(5)]
    public Collider botonEncendidoCollider;
    public Transform botonVisual;
    public Renderer ledEncendido;

    [Space(5)]
    public bool llaveMetida = false;
    public bool tapaAbierta = false;
    public bool botonActivado = false;

    [Header("2. Palanca de Cambios (Clic o Tecla C)")]
    public Collider palancaCollider;
    public Transform piezaPalanca;
    public int marchaActual = 0; // 0 = P, 1 = R, 2 = N, 3 = D
    public float anguloPasoPalanca = 13.5f;

    [Header("3. Pedales (Teclas W y S)")]
    public Transform pedalAcelerador;
    public Transform pedalFreno;
    public float anguloPedal = -25f;

    [Header("4. Tablero (Agujas Velocímetro)")]
    public Transform agujaTacometro;
    public Transform agujaSecundaria;
    public Vector3 ejeAguja = new Vector3(1f, 0f, 0f);
    public float anguloInicioAguja = -110f;
    public float anguloFinAguja = 110f;
    public float escalaAgujas = 1.6f;

    [Header("5. Movimiento del Vehículo")]
    public Vector3 direccionAvance = new Vector3(-1f, 0f, 0f);
    public float velocidadMaxima = 65f;
    public float aceleracion = 35f;
    public float velocidadGiro = 45f;

    [Header("6. Material del volante")]
    public Material materialVolante;

    private float velocidadActual = 0f;
    private float agujaSuavizada = 0f;
    private float rpmSuavizadas = 0f;
    private string mensajeAviso = "";
    private Rigidbody rb;

    private Quaternion rotInicialLlave;
    private Quaternion rotInicialTapa;
    private Vector3 posInicialBoton;
    private Quaternion rotInicialPalanca;
    private Quaternion rotInicialAcelerador;
    private Quaternion rotInicialFreno;

    private Vector3 posInicialAguja1;
    private Quaternion rotInicialAguja1;
    private Vector3 pivoteBaseAguja1;

    private Vector3 posInicialAguja2;
    private Quaternion rotInicialAguja2;
    private Vector3 pivoteBaseAguja2;

    private bool MotorEncendido => llaveMetida && tapaAbierta && botonActivado;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        if (camaraCabina == null) camaraCabina = Camera.main;
        AplicarMaterialVolante();

        // Estado inicial: todo apagado, llave afuera, tapa cerrada y palanca en P
        llaveMetida = false;
        tapaAbierta = false;
        botonActivado = false;
        marchaActual = 0;

        if (piezaLlave != null) rotInicialLlave = piezaLlave.localRotation;
        if (piezaTapa != null) rotInicialTapa = piezaTapa.localRotation;
        if (botonVisual != null) posInicialBoton = botonVisual.localPosition;
        if (piezaPalanca != null) rotInicialPalanca = piezaPalanca.localRotation;
        if (pedalAcelerador != null) rotInicialAcelerador = pedalAcelerador.localRotation;
        if (pedalFreno != null) rotInicialFreno = pedalFreno.localRotation;

        ConfigurarAguja(agujaTacometro, out posInicialAguja1, out rotInicialAguja1, out pivoteBaseAguja1);
        ConfigurarAguja(agujaSecundaria, out posInicialAguja2, out rotInicialAguja2, out pivoteBaseAguja2);

        // Colocar poses iniciales al instante
        if (piezaLlave != null) piezaLlave.localRotation = rotInicialLlave * Quaternion.Euler(rotacionLlaveAfuera);
        if (piezaTapa != null) piezaTapa.localRotation = rotInicialTapa;
        ActualizarColorLed();
    }

    void AplicarMaterialVolante()
    {
        if (materialVolante == null) return;

        foreach (Transform pieza in GetComponentsInChildren<Transform>(true))
        {
            string nombre = pieza.name.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
            if (nombre != "volante" && nombre != "steeringwheel") continue;

            Renderer renderizador = pieza.GetComponent<Renderer>();
            if (renderizador != null)
                renderizador.material = materialVolante;
        }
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
        AnimarPiezasCabina();
        ControlarPedalesYMovimiento();
        ActualizarAgujas();
    }

    void DetectarClicsYTeclasCambio()
    {
        if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
        {
            marchaActual = (marchaActual + 1) % 4;
        }

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        if (camaraCabina == null) return;

        Ray rayo = camaraCabina.ScreenPointToRay(Mouse.current.position.ReadValue());
        RaycastHit[] impactos = Physics.RaycastAll(rayo, 100f);
        Array.Sort(impactos, (a, b) => a.distance.CompareTo(b.distance));

        bool tocoLlave = false;
        bool tocoTapa = false;
        bool tocoBoton = false;
        bool tocoPalanca = false;

        foreach (RaycastHit hit in impactos)
        {
            if (llaveCollider != null && hit.collider == llaveCollider) tocoLlave = true;
            if (tapaCollider != null && hit.collider == tapaCollider) tocoTapa = true;
            if (botonEncendidoCollider != null && hit.collider == botonEncendidoCollider) tocoBoton = true;
            if (palancaCollider != null && hit.collider == palancaCollider) tocoPalanca = true;
        }

        // PASO 1: Meter / sacar la llave
        if (tocoLlave)
        {
            llaveMetida = !llaveMetida;
            if (!llaveMetida)
            {
                // Si sacas la llave, se corta la corriente, se apaga el botón y baja la tapa
                botonActivado = false;
                tapaAbierta = false;
            }
            mensajeAviso = "";
            ActualizarColorLed();
            return;
        }

        // Si la tapa está cerrada y haces clic en la zona del botón/tapa, primero se evalúa la tapa
        if (!tapaAbierta && (tocoTapa || tocoBoton))
        {
            if (!llaveMetida)
            {
                mensajeAviso = "Paso 1: Primero mete la llave";
            }
            else
            {
                tapaAbierta = true;
                mensajeAviso = "";
            }
            return;
        }

        // PASO 3: Presionar el botón START (cuando la tapa ya está levantada)
        if (tocoBoton && tapaAbierta)
        {
            if (!llaveMetida)
            {
                mensajeAviso = "Paso 1: Primero mete la llave";
            }
            else
            {
                botonActivado = !botonActivado;
                mensajeAviso = "";
                ActualizarColorLed();
            }
            return;
        }

        // Cerrar la tapa si ya estaba abierta y haces clic encima de ella
        if (tocoTapa && tapaAbierta)
        {
            tapaAbierta = false;
            botonActivado = false;
            mensajeAviso = "";
            ActualizarColorLed();
            return;
        }

        // Palanca de cambios
        if (tocoPalanca)
        {
            marchaActual = (marchaActual + 1) % 4;
        }
    }

    void AnimarPiezasCabina()
    {
        float velAnim = Time.deltaTime * 10f;

        // Animación suave de la llave
        if (piezaLlave != null)
        {
            Quaternion objetivoLlave = llaveMetida
                ? rotInicialLlave
                : rotInicialLlave * Quaternion.Euler(rotacionLlaveAfuera);
            piezaLlave.localRotation = Quaternion.Lerp(piezaLlave.localRotation, objetivoLlave, velAnim);
        }

        // Animación suave de la tapa protectora
        if (piezaTapa != null)
        {
            Quaternion objetivoTapa = tapaAbierta
                ? rotInicialTapa * Quaternion.Euler(rotacionTapaAbierta)
                : rotInicialTapa;
            piezaTapa.localRotation = Quaternion.Lerp(piezaTapa.localRotation, objetivoTapa, velAnim);
        }

        // Animación suave del botón START
        if (botonVisual != null)
        {
            Vector3 objetivoBoton = botonActivado
                ? posInicialBoton + new Vector3(0f, -0.005f, 0f)
                : posInicialBoton;
            botonVisual.localPosition = Vector3.Lerp(botonVisual.localPosition, objetivoBoton, velAnim);
        }

        // Animación suave de la palanca de cambios
        if (piezaPalanca != null)
        {
            float angulo = marchaActual * anguloPasoPalanca;
            Quaternion objetivoPalanca = rotInicialPalanca * Quaternion.Euler(angulo, 0f, 0f);
            piezaPalanca.localRotation = Quaternion.Lerp(piezaPalanca.localRotation, objetivoPalanca, velAnim);
        }
    }

    void ActualizarColorLed()
    {
        if (ledEncendido == null) return;

        Color colorLed = Color.red;      // Sin llave (apagado)
        if (llaveMetida) colorLed = Color.yellow; // Llave metida (con corriente)
        if (MotorEncendido) colorLed = Color.green; // Botón START presionado (encendido)

        ledEncendido.material.color = colorLed;
        ledEncendido.material.EnableKeyword("_EMISSION");
        ledEncendido.material.SetColor("_EmissionColor", colorLed * 2f);
    }

    void ControlarPedalesYMovimiento()
    {
        if (Keyboard.current == null) return;

        bool teclaW = Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed;
        bool teclaS = Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed;

        float giro = 0f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) giro = -1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) giro = 1f;

        if (pedalAcelerador != null)
        {
            pedalAcelerador.localRotation = teclaW
                ? rotInicialAcelerador * Quaternion.Euler(0f, 0f, anguloPedal)
                : rotInicialAcelerador;
        }

        if (pedalFreno != null)
        {
            pedalFreno.localRotation = teclaS
                ? rotInicialFreno * Quaternion.Euler(0f, 0f, anguloPedal)
                : rotInicialFreno;
        }

        if (MotorEncendido)
        {
            if (marchaActual == 3) // D: Avanza con W, frena con S
            {
                if (teclaW && !teclaS)
                    velocidadActual = Mathf.MoveTowards(velocidadActual, velocidadMaxima, aceleracion * Time.deltaTime);
                else if (teclaS)
                    velocidadActual = Mathf.MoveTowards(velocidadActual, 0f, aceleracion * 2.2f * Time.deltaTime);
                else
                    velocidadActual = Mathf.MoveTowards(velocidadActual, 0f, aceleracion * 0.8f * Time.deltaTime);
            }
            else if (marchaActual == 1) // R: Retrocede con S, frena con W
            {
                if (teclaS && !teclaW)
                    velocidadActual = Mathf.MoveTowards(velocidadActual, -velocidadMaxima * 0.5f, aceleracion * Time.deltaTime);
                else if (teclaW)
                    velocidadActual = Mathf.MoveTowards(velocidadActual, 0f, aceleracion * 2.2f * Time.deltaTime);
                else
                    velocidadActual = Mathf.MoveTowards(velocidadActual, 0f, aceleracion * 0.8f * Time.deltaTime);
            }
            else // P o N: Bloqueado/Neutro
            {
                float desacel = (teclaW || teclaS) ? aceleracion * 2.2f : aceleracion * 0.8f;
                velocidadActual = Mathf.MoveTowards(velocidadActual, 0f, desacel * Time.deltaTime);
            }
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
        bool frenando = Keyboard.current != null && (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed);
        float porcentajeVelocidad = Mathf.Clamp01(Mathf.Abs(velocidadActual) / velocidadMaxima);

        float objetivoRpm = 0f;
        if (MotorEncendido)
        {
            float rpmBase = (marchaActual == 0 || marchaActual == 2) ? 0.12f : 0.18f;
            float respuestaAcelerador = acelerando && !frenando ? 0.42f : 0f;
            float cargaMotor = (marchaActual == 3 || marchaActual == 1) ? porcentajeVelocidad * 0.38f : 0f;
            objetivoRpm = Mathf.Clamp01(rpmBase + respuestaAcelerador + cargaMotor);
        }

        rpmSuavizadas = Mathf.MoveTowards(rpmSuavizadas, objetivoRpm, Time.deltaTime * (acelerando ? 1.8f : 0.9f));
        float objetivoVelocidad = MotorEncendido ? porcentajeVelocidad : 0f;
        agujaSuavizada = Mathf.MoveTowards(agujaSuavizada, objetivoVelocidad, Time.deltaTime * 0.9f);

        float anguloRpm = Mathf.Lerp(anguloInicioAguja, anguloFinAguja, rpmSuavizadas);
        float anguloVelocidad = Mathf.Lerp(anguloInicioAguja, anguloFinAguja, agujaSuavizada);
        RotarAguja(agujaTacometro, posInicialAguja1, rotInicialAguja1, pivoteBaseAguja1, anguloRpm);
        RotarAguja(agujaSecundaria, posInicialAguja2, rotInicialAguja2, pivoteBaseAguja2, anguloVelocidad);
    }

    void RotarAguja(Transform aguja, Vector3 posIni, Quaternion rotIni, Vector3 pivoteBase, float angulo)
    {
        if (aguja == null) return;

        aguja.localPosition = posIni;
        aguja.localRotation = rotIni;

        Vector3 pivoteMundo = aguja.TransformPoint(pivoteBase);
        Vector3 ejeMundo = transform.TransformDirection(ejeAguja.normalized);
        aguja.RotateAround(pivoteMundo, ejeMundo, angulo);
    }

    void OnGUI()
    {
        float escala = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(escala, escala, 1f));

        GUIStyle caja = new GUIStyle(GUI.skin.box);
        caja.wordWrap = true;
        caja.fontSize = 15;
        caja.alignment = TextAnchor.UpperLeft;
        caja.normal.textColor = Color.white;

        string[] nombresMarcha = { "P (Parking)", "R (Reversa)", "N (Neutro)", "D (Avance)" };
        string txtLlave = llaveMetida ? "ADENTRO (Corriente ON)" : "AFUERA";
        string txtTapa = tapaAbierta ? "LEVANTADA" : "CERRADA";
        string txtBoton = botonActivado ? "ENCENDIDO" : "APAGADO";
        int kmh = Mathf.RoundToInt(Mathf.Abs(velocidadActual) * 1.8f);
        int rpm = MotorEncendido ? Mathf.RoundToInt(Mathf.Lerp(800f, 6000f, rpmSuavizadas)) : 0;

        GUI.Box(new Rect(15, 15, 355, 155),
            $"1. Llave: {txtLlave}  [Clic llave]\n" +
            $"2. Tapa botón: {txtTapa}  [Clic tapa]\n" +
            $"3. Botón START: {txtBoton}  [Clic botón]\n" +
            $"Palanca: {nombresMarcha[marchaActual]}  [Clic o C]\n" +
            $"RPM: {rpm} rpm\n" +
            $"Velocidad: {kmh} km/h\n" +
            $"{mensajeAviso}", caja);
    }
}
