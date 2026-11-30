# DOCUMENTO 02: ESPECIFICACIÓN DE REQUISITOS FUNCIONALES (RF)
## SISTEMA DE GESTIÓN CREDITICIA Y EVALUACIÓN BIOMÉTRICA CREDIPLUS

---

## 1. INTRODUCCIÓN

Este documento define la totalidad de los Requisitos Funcionales (RF) implementados en la plataforma **CrediPlus**, extraídos directamente del análisis del código fuente en ASP.NET Core 8 MVC, sus servicios especializados y la base de datos MySQL en Aiven. Cada requisito especifica actores, datos de entrada, procesos internos, salidas, reglas de negocio y evidencia de código comprobada.

---

## 2. CATÁLOGO DETALLADO DE REQUISITOS FUNCIONALES

### RF-001: Registro de Clientes con Verificación OTP de Correo
- **Código:** RF-001
- **Nombre:** Registro de usuario cliente con comprobación previa de identidad y correo
- **Actor Responsable:** Usuario Invitado / Prospecto
- **Módulo:** Autenticación y Onboarding
- **Datos de Entrada:** DNI (8 dígitos), nombres, apellidos, teléfono (9 dígitos comenzando en 9), correo electrónico (Gmail), contraseña, confirmar contraseña, código de verificación OTP.
- **Proceso Realizado:**
  1. Valida el formato del DNI mediante expresión regular `^\d{8}$` y comprueba que no exista en la tabla `usuario`.
  2. Valida el número celular (`^9\d{8}$`) y unicidad.
  3. Valida el correo contra el patrón de correo permitido y verifica que el código OTP coincida con el valor temporal almacenado en sesión generado por `EmailService`.
  4. Valida la complejidad de la contraseña mediante `PasswordPolicyHelper`.
  5. Hashea la contraseña de forma segura.
  6. Inserta el registro en `usuario` con `Rol = "Cliente"`, `EstadoActivo = 1`, `FechaRegistro = PeruTimeHelper.ObtenerHoraPeru()`.
- **Resultado Esperado:** Respuesta JSON `{ ok: true, mensaje: "Registro exitoso" }` y cuenta habilitada.
- **Reglas de Negocio:**
  - El DNI y celular deben ser únicos en toda la plataforma.
  - No se permite persistir usuarios si el código OTP no fue validado previamente en la sesión.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-001
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L308-L395), [UsuariService.cs](file:///d:/TrabajoCredito/trabajo/Service/UsuariService.cs), [PasswordPolicyHelper.cs](file:///d:/TrabajoCredito/trabajo/Service/PasswordPolicyHelper.cs).

---

### RF-002: Generación y Almacenamiento de Embedding Biométrico de Voz
- **Código:** RF-002
- **Nombre:** Extracción de características biométricas vocales mediante modelo neuronal
- **Actor Responsable:** Cliente
- **Módulo:** Seguridad y Autenticación Biométrica
- **Datos de Entrada:** Archivo de audio grabado (`IFormFile audio`, WebM/WAV) y frase de seguridad asignada.
- **Proceso Realizado:**
  1. Recibe el flujo de audio del navegador y lo convierte mediante FFmpeg a formato WAV PCM 16 kHz, 16-bit, mono.
  2. Pasa el audio procesado a `ServicioEmbeddingVoz`, que ejecuta el modelo ONNX `ecapa-speaker-v1.onnx` mediante `Microsoft.ML.OnnxRuntime`.
  3. Extrae un vector de características normalizado de 192 números de coma flotante (`float[192]`).
  4. Serializa los 192 floats en un arreglo binario de 768 bytes (`Buffer.BlockCopy`).
  5. Actualiza la columna `EmbeddingVoz` y `FraseVoz` en la tabla `usuario` y marca `VozHabilitadaLogin = true`.
- **Resultado Esperado:** Array binario de 768 bytes guardado en base de datos y respuesta `{ ok: true, mensaje: "Voz registrada exitosamente" }`.
- **Reglas de Negocio:**
  - El audio debe contener señal acústica válida con duración mínima y sin saturación.
  - La dimensión del embedding debe ser exactamente de 192 dimensiones.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-002
- **Evidencia de Implementación:** [ServicioEmbeddingVoz.cs](file:///d:/TrabajoCredito/trabajo/Service/ServicioEmbeddingVoz.cs#L10-L120), [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L907-L1050).

---

### RF-003: Autenticación Primaria con DNI y Contraseña
- **Código:** RF-003
- **Nombre:** Verificación de credenciales de acceso primarias
- **Actor Responsable:** Usuario (Cliente, Analista, Administrador)
- **Módulo:** Autenticación y Control de Acceso
- **Datos de Entrada:** DNI (8 dígitos), contraseña en texto claro, token reCAPTCHA v3.
- **Proceso Realizado:**
  1. Valida el token de seguridad con `IRecaptchaService.ValidarTokenAsync`.
  2. Verifica que no existan bloqueos temporales activos por intentos fallidos.
  3. Busca al usuario por DNI en `UsuarioContext.Usuario`.
  4. Comprueba el estado activo (`EstadoActivo == 1`).
  5. Compara la contraseña mediante el verificador de hash seguro.
  6. Si es correcto, reinicia el contador de fallos. Si el usuario requiere segundo factor vocal, guarda las variables de sesión pendientes. Si no requiere segundo factor, emite la cookie de autenticación con `ClaimTypes.Role`.
- **Resultado Esperado:** JSON con `{ ok: true, requiereVoz: true/false, urlDestino: "..." }`.
- **Reglas de Negocio:**
  - El acceso se deniega de inmediato si el usuario está inactivo o suspendido.
  - Las contraseñas incorrectas decrementan los intentos restantes.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-003
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L620-L750).

---

### RF-004: Verificación Anti-Bot mediante Google reCAPTCHA v3
- **Código:** RF-004
- **Nombre:** Mitigación de tráfico automatizado y protección de endpoints
- **Actor Responsable:** Sistema / Google reCAPTCHA
- **Módulo:** Seguridad Perimetral
- **Datos de Entrada:** Token generado por el cliente `g-recaptcha-response`, acción esperada (`iniciar_sesion`, `registro`, `recuperar_clave`), dirección IP remota.
- **Proceso Realizado:**
  1. `RecaptchaService` realiza una llamada POST segura a `https://www.google.com/recaptcha/api/siteverify`.
  2. Evalúa que `success == true`.
  3. Evalúa que la puntuación devuelta por Google sea mayor o igual al umbral mínimo (`Score >= 0.5`).
  4. Comprueba que el parámetro `action` devuelto coincida exactamente con la acción esperada para prevenir ataques de repetición cross-form.
  5. En producción, valida que el hostname coincida con el dominio autorizado de Northflank.
  6. Controla de forma segura el código de error `timeout-or-duplicate`.
- **Resultado Esperado:** `RecaptchaVerificationResult` con `Valido = true` o rechazo con mensaje comprensible.
- **Reglas de Negocio:**
  - La ausencia de credenciales en producción (`Environment.IsProduction()`) rechaza estrictamente la petición sin bypass permisivo.
  - En desarrollo (`Development`), opera en fallback tolerante para no bloquear localhost si no hay conexión externa.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-001, HU-003, HU-006
- **Evidencia de Implementación:** [RecaptchaService.cs](file:///d:/TrabajoCredito/trabajo/Service/RecaptchaService.cs), [IRecaptchaService.cs](file:///d:/TrabajoCredito/trabajo/Service/IRecaptchaService.cs).

---

### RF-005: Control de Intentos Fallidos y Bloqueo Temporal de Acceso
- **Código:** RF-005
- **Nombre:** Mecanismo anti-fuerza bruta de inicio de sesión
- **Actor Responsable:** Sistema
- **Módulo:** Autenticación y Seguridad
- **Datos de Entrada:** DNI consultado, dirección IP del cliente.
- **Proceso Realizado:**
  1. Al fallar la contraseña, incrementa el contador de intentos fallidos asociado al DNI/IP en memoria compartida y sesión.
  2. Si el contador alcanza el límite institucional (3 fallos consecutivos), calcula una marca de tiempo Unix con vencimiento en 60 segundos (`DateTimeOffset.UtcNow.AddSeconds(60)`).
  3. Toda petición entrante mientras el temporizador esté activo es abortada en la primera línea de ejecución, devolviendo los segundos restantes de penalización.
  4. Al transcurrir los 60 segundos, el bloqueo se levanta automáticamente y se restablecen los 3 intentos.
- **Resultado Esperado:** Respuesta `{ ok: false, bloqueado: true, segundosRestantes: N }` sin consumir recursos de base de datos durante el bloqueo.
- **Reglas de Negocio:**
  - El bloqueo aplica de manera transversal independientemente del navegador, sesión o pestaña utilizada por el atacante.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-003
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L625-L650), métodos `ObtenerSegundosBloqueoLogin` y `RegistrarFalloLogin`.

---

### RF-006: Verificación Biométrica de Voz en Segundo Factor (MFA)
- **Código:** RF-006
- **Nombre:** Comparación biométrica acústica mediante similitud de coseno
- **Actor Responsable:** Cliente
- **Módulo:** Autenticación y Seguridad Biométrica
- **Datos de Entrada:** Audio grabado (`audio`), identificador de usuario en sesión temporal.
- **Proceso Realizado:**
  1. Convierte el audio a formato estándar 16 kHz.
  2. Extrae el embedding de prueba de 192 dimensiones con el modelo ECAPA-TDNN.
  3. Carga el embedding registrado desde la base de datos (`usuario.EmbeddingVoz`).
  4. Calcula la similitud de coseno entre ambos vectores normalizados:
     $$\text{Similitud} = \frac{\mathbf{A} \cdot \mathbf{B}}{\|\mathbf{A}\| \|\mathbf{B}\|}$$
  5. Si la similitud supera el umbral de aceptación biométrico (0.70 o superior), valida la frase hablada.
  6. Superada la prueba, emite la sesión de autenticación por cookies y limpia las variables de sesión temporal.
- **Resultado Esperado:** Acceso concedido con redirección a `/Login/DashboardCliente`.
- **Reglas de Negocio:**
  - Máximo 3 intentos de voz; al tercer fallo se bloquea el acceso por voz por 5 minutos y se activa la alternativa por correo electrónico.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-004
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L1576-L1850).

---

### RF-007: Autenticación Alternativa por Código OTP de Correo
- **Código:** RF-007
- **Nombre:** Fallback de autenticación por código de un solo uso
- **Actor Responsable:** Cliente
- **Módulo:** Autenticación y Seguridad
- **Datos de Entrada:** Código numérico de 6 dígitos ingresado por el usuario.
- **Proceso Realizado:**
  1. `/Login/EnviarCodigoLogin` genera una clave aleatoria de 6 dígitos numéricos.
  2. Asocia el código a la sesión con expiración de 5 minutos.
  3. Envía el correo mediante `EmailService.EnviarCorreoAsync`.
  4. `/Login/VerificarCodigoLogin` compara el código enviado.
  5. Si coincide, autoriza la sesión formal y remueve el código de memoria.
- **Resultado Esperado:** Emisión de cookie de sesión y acceso exitoso.
- **Reglas de Negocio:**
  - Cada código solo puede ser utilizado una única vez.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-005
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L3124-L3250), [EmailService.cs](file:///d:/TrabajoCredito/trabajo/Service/EmailService.cs).

---

### RF-008: Renovación y Regrabación de Patrón Biométrico de Voz
- **Código:** RF-008
- **Nombre:** Actualización autorizada de vector de voz con desafío OTP
- **Actor Responsable:** Cliente
- **Módulo:** Gestión de Perfil y Biometría
- **Datos de Entrada:** Audio con nueva muestra de voz, código OTP enviado al correo.
- **Proceso Realizado:**
  1. El usuario solicita renovar su voz ante fallas reiteradas o cambio de entorno acústico.
  2. El sistema envía un OTP de autorización al correo registrado.
  3. El usuario valida el OTP en `/Login/VerificarOtpRenovacionVoz`.
  4. Una vez validado, el endpoint `/Login/RenovarVozLogin` procesa el nuevo audio, extrae el embedding y sobrescribe `usuario.EmbeddingVoz`.
- **Resultado Esperado:** Embedding vocal actualizado y confirmado.
- **Reglas de Negocio:**
  - No se permite renovar la voz sin superar la verificación por correo electrónico.
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-002, HU-006
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L3395-L3700).

---

### RF-009: Restablecimiento de Contraseña por Correo Electrónico
- **Código:** RF-009
- **Nombre:** Flujo seguro de recuperación de credenciales
- **Actor Responsable:** Usuario
- **Módulo:** Gestión de Perfil y Seguridad
- **Datos de Entrada:** DNI, correo electrónico, código de verificación, nueva contraseña.
- **Proceso Realizado:**
  1. `/Login/SolicitarRecuperacion` comprueba la coincidencia exacta de DNI y correo en `usuario`.
  2. Genera un token criptográfico en sesión con tiempo de vida de 15 minutos.
  3. Despacha el correo de recuperación.
  4. El usuario verifica el código en `/Login/VerificarCodigoRecuperacion`.
  5. En `/Login/CambiarContrasenaRecuperada`, el usuario envía la nueva clave; el sistema valida la política de contraseñas, hashea la contraseña y actualiza la base de datos.
- **Resultado Esperado:** Contraseña cambiada con éxito y redirección a login.
- **Reglas de Negocio:**
  - El token expira automáticamente tras 15 minutos.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-006
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L2031-L2800).

---

### RF-010: Simulación de Créditos y Cálculo de Cronograma
- **Código:** RF-010
- **Nombre:** Cálculo matemático de financiamiento y proyección de cuotas
- **Actor Responsable:** Cliente / Prospecto
- **Módulo:** Motor Financiero
- **Datos de Entrada:** Monto solicitado ($M \in [500, 50000]$), Plazo en meses ($P \in [3, 36]$).
- **Proceso Realizado:**
  1. Calcula el Interés Total:
     $$I_{\text{total}} = M \times 0.10$$
  2. Calcula el Monto Total de Deuda:
     $$M_{\text{total}} = M + I_{\text{total}} = M \times 1.10$$
  3. Calcula el valor de la Cuota Fija Mensual:
     $$C = \frac{M_{\text{total}}}{P}$$
  4. Genera la tabla de fechas mensuales proyectadas a partir de la fecha actual.
- **Resultado Esperado:** Tabla visual de amortización y valores calculados en pantalla.
- **Reglas de Negocio:**
  - La tasa de interés de la política institucional es del 10% fijo sobre el capital.
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-007
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L4931), [simulador-credito.js](file:///d:/TrabajoCredito/trabajo/wwwroot/js/simulador-credito.js), [ServicioEvaluacionCrediticia.cs](file:///d:/TrabajoCredito/trabajo/Service/ServicioEvaluacionCrediticia.cs#L96-L105).

---

### RF-011: Registro y Postulación de Solicitud de Crédito
- **Código:** RF-011
- **Nombre:** Creación de expediente crediticio con sustentos adjuntos
- **Actor Responsable:** Cliente
- **Módulo:** Solicitudes y Créditos
- **Datos de Entrada:** Monto, plazo, ingreso mensual neto, gastos mensuales, ocupación, empresa, motivo, declaración de otros créditos, archivo de sustento de ingresos (`IFormFile`).
- **Proceso Realizado:**
  1. Verifica que el cliente no tenga solicitudes en estado `"En Evaluación"` ni créditos vigentes impagos.
  2. Valida rangos: Monto entre S/ 500 y S/ 50,000; Plazo entre 3 y 36 meses.
  3. Guarda el comprobante de sustento en disco con nombre GUID sanitizado.
  4. Crea la entidad en `solicitud_credito` con estado `"En Evaluación"`.
  5. Inserta registro inicial en `historial_estado` con `Estado = "En Evaluación"` y `Responsable = "Cliente"`.
- **Resultado Esperado:** Solicitud creada con ID asignado y confirmación en pantalla.
- **Reglas de Negocio:**
  - Un cliente no puede tener dos solicitudes en evaluación simultáneamente.
  - Créditos aprobados con saldo impago impiden solicitar nuevos préstamos.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-008
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L4044-L4240).

---

### RF-012: Modificación de Monto y Plazo en Solicitudes en Evaluación
- **Código:** RF-012
- **Nombre:** Edición de parámetros de solicitud antes del dictamen del analista
- **Actor Responsable:** Cliente
- **Módulo:** Solicitudes y Créditos
- **Datos de Entrada:** `idSolicitud`, `nuevoMonto`, `nuevoPlazo`.
- **Proceso Realizado:**
  1. Comprueba que la solicitud pertenezca al usuario en sesión (`Anti-IDOR`).
  2. Comprueba que el estado sea estrictamente `"En Evaluación"`.
  3. Actualiza el monto y plazo en `solicitud_credito`.
  4. Asienta la modificación en `historial_estado`.
- **Resultado Esperado:** Valores actualizados en la base de datos.
- **Reglas de Negocio:**
  - Solicitudes aprobadas, rechazadas o canceladas no pueden ser editadas.
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-010
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L5169-L5240).

---

### RF-013: Desistimiento y Cancelación Voluntaria de Solicitud en Evaluación
- **Código:** RF-013
- **Nombre:** Cancelación de trámite a solicitud del titular
- **Actor Responsable:** Cliente
- **Módulo:** Solicitudes y Créditos
- **Datos de Entrada:** `idSolicitud`, `motivo` del desistimiento.
- **Proceso Realizado:**
  1. Verifica pertenencia de la solicitud al cliente.
  2. Valida que el estado actual sea `"En Evaluación"`.
  3. Cambia el estado a `"Cancelado"`.
  4. Inserta el registro en `cancelacion_evaluacion`.
  5. Inserta traza en `historial_estado` con `Responsable = "Cliente"` y motivo especificado.
- **Resultado Esperado:** Solicitud cancelada formalmente preservando la integridad de todas las tablas relacionadas.
- **Reglas de Negocio:**
  - El motivo no puede ser vacío o puros espacios en blanco.
  - Créditos ya aprobados o desembolsados no pueden ser cancelados mediante este flujo.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-010
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L5514-L5620).

---

### RF-014: Consulta y Descarga de Cronograma Oficial de Pagos
- **Código:** RF-014
- **Nombre:** Visualización y exportación de cronograma de crédito otorgado
- **Actor Responsable:** Cliente / Analista / Administrador
- **Módulo:** Cobranzas y Pagos
- **Datos de Entrada:** `idSolicitud`.
- **Proceso Realizado:**
  1. Valida permisos sobre la solicitud.
  2. Recupera la cabecera `cronograma` y el detalle de cuotas de `cuota` ordenadas por número de cuota.
  3. Muestra o despacha por correo el cronograma formal con desglose de cuota, amortización, interés y fechas límite.
- **Resultado Esperado:** Cronograma estructurado visualmente o remitido en PDF.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-009, HU-023
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L4428-L4500), [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs#L1489-L1550).

---

### RF-015: Registro de Pago de Cuota Individual con Comprobante
- **Código:** RF-015
- **Nombre:** Carga de váucher para amortización de cuota de crédito
- **Actor Responsable:** Cliente
- **Módulo:** Cobranzas y Pagos
- **Datos de Entrada:** `idCuota`, `metodoPago` (Yape, Plin, Transferencia), `codigoOperacion`, `fechaPago`, `archivo` (váucher de pago).
- **Proceso Realizado:**
  1. Valida que la cuota exista y pertenezca al cliente.
  2. Valida que el código de operación bancario no esté duplicado en `pago_cuota`.
  3. Almacena la imagen del váucher en el directorio seguro del servidor.
  4. Inserta el registro en `pago_cuota` con `Estado = "En Revisión"`.
  5. Actualiza la cuota a `Estado = "En Revisión"`.
- **Resultado Esperado:** Cuota en revisión y comprobante asignado para validación del analista.
- **Reglas de Negocio:**
  - El pago no se da por saldado hasta que un analista lo apruebe.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-011
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L5250-L5340).

---

### RF-016: Liquidación Anticipada Total de Crédito con Control Anti-Tampering
- **Código:** RF-016
- **Nombre:** Pago total de deuda pendiente con validación de integridad monetaria
- **Actor Responsable:** Cliente
- **Módulo:** Cobranzas y Pagos
- **Datos de Entrada:** `idSolicitud`, `montoLiquidacion`, `codigoOperacion`, `metodoPago`, `archivo` (comprobante).
- **Proceso Realizado:**
  1. El servidor calcula de manera independiente el saldo insoluto total sumando las cuotas pendientes del crédito.
  2. Aplica control anti-tampering: si el monto enviado desde el cliente difiere del cálculo del servidor, la transacción se aborta de inmediato por riesgo de fraude.
  3. Almacena el váucher y crea el registro en `pago_cancelacion`.
  4. Pone la solicitud en estado de revisión de liquidación.
- **Resultado Esperado:** Registro en `pago_cancelacion` y solicitud en trámite de cierre definitivo.
- **Reglas de Negocio:**
  - Se prohíbe la alteración de montos en cliente (Client-Side Tampering / F12).
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-012
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L4939-L5100).

---

### RF-017: Chat Bidireccional Cliente-Analista sobre Solicitud
- **Código:** RF-017
- **Nombre:** Canal de mensajería contextualizado por expediente crediticio
- **Actor Responsable:** Cliente / Analista
- **Módulo:** Mensajería y Soporte
- **Datos de Entrada:** `idSolicitud`, `textoMensaje`, `imagenAdjunta` (opcional).
- **Proceso Realizado:**
  1. Valida que el remitente sea el cliente propietario o el analista asignado a la solicitud.
  2. Valida token antifalsificación.
  3. Si incluye imagen, valida extensión y tamaño, guardándola en `wwwroot/imagenesChat`.
  4. Inserta el mensaje en la tabla `mensaje` con marca temporal y remitente.
- **Resultado Esperado:** Mensaje persistido y visible para la contraparte en el modal de chat.
- **Reglas de Negocio:**
  - El acceso a las imágenes está restringido por el endpoint seguro `/imagenesChat/{archivo}` con control estricto de propiedad (Anti-IDOR).
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-013, HU-024
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L7590), [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs#L2820), [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L535-L587).

---

### RF-018: Calificación de Servicio y Envío de Reseñas
- **Código:** RF-018
- **Nombre:** Registro de satisfacción del cliente
- **Actor Responsable:** Cliente
- **Módulo:** Experiencia del Cliente
- **Datos de Entrada:** `calificacion` (número entero de 1 a 5 estrellas), `comentario`.
- **Proceso Realizado:**
  1. Valida que la calificación esté en el rango de 1 a 5.
  2. Asocia la reseña al cliente en sesión.
  3. Inserta el registro en `comentario_cliente`.
- **Resultado Esperado:** Reseña guardada y visible en el panel del analista y landing page pública.
- **Prioridad:** Baja
- **Historia de Usuario Relacionada:** HU-018
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L5719-L5750).

---

### RF-019: Vinculación de Dispositivo Móvil Authenticator (APK)
- **Código:** RF-019
- **Nombre:** Gestión de dispositivos móviles para autenticación secundaria
- **Actor Responsable:** Cliente
- **Módulo:** Seguridad y Autenticador Móvil
- **Datos de Entrada:** Identificador de dispositivo, clave pública de vinculación.
- **Proceso Realizado:**
  1. Genera desafío de vinculación para la aplicación móvil CrediPlus Authenticator.
  2. Registra el dispositivo en `autenticador_dispositivo`.
  3. Permite la descarga del instalador Android mediante `/Login/DescargarAuthenticator` (sirviendo el archivo con MIME type `application/vnd.android.package-archive`).
- **Resultado Esperado:** Dispositivo móvil vinculado para confirmaciones push/TOTP.
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-020
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L5905-L6600), [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L498-L501).

---

### RF-020: Motor de Evaluación Crediticia y Ratios Financieros
- **Código:** RF-020
- **Nombre:** Cálculo automatizado de viabilidad financiera y clasificación de riesgo
- **Actor Responsable:** Sistema / Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia / Motor de Riesgo
- **Datos de Entrada:** Ingreso mensual declarado, gastos mensuales, monto solicitado, plazo, deudas activas, deudas pagadas, deudas vencidas, historial crediticio externo SBS/Infocorp.
- **Proceso Realizado:**
  1. `IServicioEvaluacionCrediticia.Evaluar(...)` sanitiza las entradas.
  2. Calcula Capacidad de Pago = $30\%$ del ingreso mensual.
  3. Calcula Disponible de Préstamo = $\text{Capacidad de Pago} \times 10.5$.
  4. Calcula Cuota Mensual = $\frac{\text{Monto} \times 1.10}{\text{Plazo}}$.
  5. Clasifica el riesgo en:
     - **BAJO:** Sin deudas vencidas, cuota menor al 80% de la capacidad de pago.
     - **MEDIO:** Deudas activas moderadas, cuota dentro de la capacidad de pago.
     - **ALTO:** Cuota muy cercana al límite de ingresos netos o deudas previas en observación.
     - **CRÍTICO:** Deudas vencidas registradas o cuota superior a la capacidad de pago real.
  6. Asigna posición angular del tacómetro (`-70deg`, `-20deg`, `35deg`, `70deg`) y lista de advertencias.
- **Resultado Esperado:** Objeto `ResultadoEvaluacionRiesgo` con clasificación, ratios y alertas para la toma de decisiones.
- **Reglas de Negocio:**
  - Ningún crédito cuya cuota supere el 100% de la capacidad de pago puede clasificarse como riesgo bajo o medio.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-017
- **Evidencia de Implementación:** [ServicioEvaluacionCrediticia.cs](file:///d:/TrabajoCredito/trabajo/Service/ServicioEvaluacionCrediticia.cs), [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs#L133-L210).

---

### RF-021: Detección Automática de Inconsistencias Declarativas
- **Código:** RF-021
- **Nombre:** Validación cruzada de declaraciones del cliente frente al historial crediticio
- **Actor Responsable:** Sistema
- **Módulo:** Mesa de Evaluación Crediticia / Motor de Riesgo
- **Datos de Entrada:** Campo `DeclaroOtrosCreditos` (booleano) vs registros en `HISTORIAL_CREDITO` y `RESUMEN_CREDITICIO`.
- **Proceso Realizado:**
  1. Si el cliente marcó que no tiene otros créditos (`declaroOtrosCreditos == false`), pero en la base de datos se registran deudas activas o vencidas ($> 0$), el motor activa la bandera `TieneInconsistenciaDeclarativa = true`.
  2. Agrega una advertencia destacada en el expediente del analista alertando sobre posible falsedad en la declaración.
- **Resultado Esperado:** Alerta visible de discrepancia en el panel de evaluación.
- **Reglas de Negocio:**
  - Las inconsistencias incrementan automáticamente el nivel de riesgo evaluado.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-017
- **Evidencia de Implementación:** [ServicioEvaluacionCrediticia.cs](file:///d:/TrabajoCredito/trabajo/Service/ServicioEvaluacionCrediticia.cs#L140-L155).

---

### RF-022: Aprobación de Solicitud y Emisión del Cronograma de Cuotas
- **Código:** RF-022
- **Nombre:** Formalización de crédito y cálculo de amortizaciones
- **Actor Responsable:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia
- **Datos de Entrada:** `idSolicitud`, fecha inicial de pago.
- **Proceso Realizado:**
  1. Valida que la solicitud esté en `"En Evaluación"`.
  2. Actualiza el estado a `"Aprobado"`.
  3. Crea el registro maestro en `cronograma` con el monto total del préstamo e intereses.
  4. Genera e inserta cada una de las cuotas en `cuota` con su número consecutivo, monto de cuota, fecha de vencimiento (espaciada a 30 días) y estado inicial `"Pendiente"`.
  5. Inserta traza en `historial_estado` con `Responsable = "Analista"`.
  6. Despacha correo de notificación al solicitante.
- **Resultado Esperado:** Crédito aprobado y cronograma de cuotas exigible listo para cobranza.
- **Reglas de Negocio:**
  - La sumatoria de las cuotas generadas debe coincidir exactamente con el total del crédito aprobado.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-018
- **Evidencia de Implementación:** [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs#L787-L950).

---

### RF-023: Rechazo Motivado de Solicitud de Crédito
- **Código:** RF-023
- **Nombre:** Denegación de solicitud con registro formal del motivo
- **Actor Responsable:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia
- **Datos de Entrada:** `idSolicitud`, `motivoRechazo`.
- **Proceso Realizado:**
  1. Valida que el motivo de rechazo no esté vacío.
  2. Actualiza `solicitud_credito.Estado = "Rechazado"`.
  3. Inserta registro en `historial_estado` con el motivo detallado.
  4. Remite correo al cliente indicando el resultado de la evaluación.
- **Resultado Esperado:** Solicitud cerrada en estado `"Rechazado"`.
- **Reglas de Negocio:**
  - El motivo queda archivado de manera inmutable para fines de auditoría.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-019
- **Evidencia de Implementación:** [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs#L654-L720).

---

### RF-024: Emisión de Contrapropuesta Crediticia
- **Código:** RF-024
- **Nombre:** Propuesta de monto o plazo alternativo al cliente
- **Actor Responsable:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia
- **Datos de Entrada:** `idSolicitud`, `nuevoMontoPropuesto`, `nuevoPlazoPropuesto`, `observaciones`.
- **Proceso Realizado:**
  1. Inserta la oferta en la tabla `propuesta_credito`.
  2. Modifica el estado de la solicitud para que el cliente pueda revisarla en su panel.
  3. Envía notificación al solicitante.
- **Resultado Esperado:** Contrapropuesta registrada y pendiente de aceptación por el cliente.
- **Reglas de Negocio:**
  - El monto contrapropuesto debe encontrarse dentro de los límites de capacidad de pago evaluados.
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-020
- **Evidencia de Implementación:** [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs#L1189-L1250).

---

### RF-025: Conciliación, Aprobación y Rechazo de Pagos de Cuotas
- **Código:** RF-025
- **Nombre:** Validación operativa de comprobantes bancarios por el analista
- **Actor Responsable:** Analista de Crédito
- **Módulo:** Cobranzas y Gestión de Pagos
- **Datos de Entrada:** `idPagoCuota`, acción (`Aprobar` o `Rechazar`), `motivo` (en caso de rechazo).
- **Proceso Realizado:**
  1. Si se aprueba (`/Analista/AprobarPagoCuota`):
     - La cuota pasa a estado `"Pagado"`.
     - `pago_cuota.Estado = "Aprobado"`.
     - Si todas las cuotas del cronograma están en `"Pagado"`, el crédito completo pasa a estado `"Cancelado/Completado"`.
  2. Si se rechaza (`/Analista/RechazarPagoCuota`):
     - `pago_cuota.Estado = "Rechazado"`.
     - La cuota retorna a `"Pendiente"` (o `"Vencido"`).
     - Se notifica el motivo al cliente para regularización.
- **Resultado Esperado:** Cuota conciliada contablemente.
- **Reglas de Negocio:**
  - El cierre de un crédito ocurre automáticamente al comprobar el pago del 100% de las cuotas.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-021
- **Evidencia de Implementación:** [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs#L2697-L2760).

---

### RF-026: Gestión y Decisión sobre Cancelaciones Voluntarias
- **Código:** RF-026
- **Nombre:** Resolución de desistimientos solicitados por clientes
- **Actor Responsable:** Analista de Crédito
- **Módulo:** Auditoría y Cancelaciones
- **Datos de Entrada:** `idSolicitud`, `decision` ("Aceptar" / "Rechazar"), `verificado` (booleano), `observacion`.
- **Proceso Realizado:**
  1. Consulta el registro en `cancelacion_evaluacion`.
  2. Asienta la resolución en `cancelacion_evaluacion` y en `historial_estado`.
  3. Cierra o mantiene activa la solicitud según la decisión fundamentada.
- **Resultado Esperado:** Trámite de cancelación concluido con auditoría completa.
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-022
- **Evidencia de Implementación:** [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs#L1756-L1850).

---

### RF-027: Calendario Operativo de Revisiones y Vencimientos
- **Código:** RF-027
- **Nombre:** Agenda de seguimiento de expedientes y pagos para analistas
- **Actor Responsable:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia
- **Datos de Entrada:** Mes y año a consultar.
- **Proceso Realizado:**
  1. Consulta las cuotas por vencer en el mes y las solicitudes programadas para revisión.
  2. Mapea los eventos a objetos `RevisionCalendarioViewModel`.
  3. Despliega la vista interactiva de calendario en `/Analista/CalendarioRevisiones`.
- **Resultado Esperado:** Calendario mensual con eventos de cobro y revisión clasificados por color.
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-015
- **Evidencia de Implementación:** [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs#L2097-L2150).

---

### RF-028: Dashboard Ejecutivo y Consolidado General de Cartera
- **Código:** RF-028
- **Nombre:** Consolidación de indicadores financieros para la alta dirección
- **Actor Responsable:** Administrador
- **Módulo:** Gestión Administrativa y Control Estratégico
- **Datos de Entrada:** Rango de fechas (opcional).
- **Proceso Realizado:**
  1. Calcula la sumatoria total de montos colocados en solicitudes con `Estado = "Aprobado"`.
  2. Calcula el total cobrado a través de `pago_cuota` y `pago_cancelacion` en estado `"Aprobado"`.
  3. Calcula el total de intereses ganados institucionales.
  4. Calcula el ratio de morosidad global.
  5. Desglosa el rendimiento por cada analista registrado.
- **Resultado Esperado:** Métricas y gráficos de rendimiento financiero en `/Administrador/ProgramaAdministrador`.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-025
- **Evidencia de Implementación:** [AdministradorController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AdministradorController.cs#L277-L450).

---

### RF-029: Gestión de Analistas y Reasignación de Cartera en Bloque
- **Código:** RF-029
- **Nombre:** Creación, activación, desactivación y transferencia masiva de solicitudes
- **Actor Responsable:** Administrador
- **Módulo:** Gestión de Analistas
- **Datos de Entrada:** Datos del analista, `idAnalistaOrigen`, `idAnalistaDestino`.
- **Proceso Realizado:**
  1. Permite crear nuevos usuarios con `Rol = "Analista"`.
  2. Permite desactivar cuentas mediante borrado lógico (`EstadoActivo = 0`).
  3. En `/Administrador/ReemplazarAnalistaExistente`, ejecuta una actualización en bloque de todas las solicitudes activas asociadas al analista saliente hacia el analista entrante de forma transaccional.
- **Resultado Esperado:** Cartera reasignada sin pérdida de continuidad operativa.
- **Reglas de Negocio:**
  - No se permite eliminar físicamente analistas con historial de evaluaciones por integridad referencial.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-026
- **Evidencia de Implementación:** [AdministradorController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AdministradorController.cs#L32-L250).

---

### RF-030: Administración y Auditoría Centralizada de Clientes
- **Código:** RF-030
- **Nombre:** Búsqueda, edición y bloqueo administrativo de clientes
- **Actor Responsable:** Administrador
- **Módulo:** Gestión de Clientes
- **Datos de Entrada:** Término de búsqueda (DNI, nombres), filtro de estado, número de página.
- **Proceso Realizado:**
  1. Realiza consulta paginada sobre la tabla `usuario` filtrando por `Rol = "Cliente"`.
  2. Permite editar teléfono, correo y estado activo (`/Administrador/EditarClienteAdmin`).
  3. Permite suspender el acceso de clientes con riesgo de fraude o morosidad reiterada (`/Administrador/EliminarClienteAdmin`).
- **Resultado Esperado:** Cartera de clientes gestionada y auditada.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-027
- **Evidencia de Implementación:** [AdministradorController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AdministradorController.cs#L3910-L4150).

---

### RF-031: Monitoreo Integral y Conciliación de Pagos
- **Código:** RF-031
- **Nombre:** Supervisión contable de transacciones bancarias
- **Actor Responsable:** Administrador
- **Módulo:** Conciliación Contable y Pagos
- **Datos de Entrada:** Filtro por método de pago, estado, rango de fechas y buscador de código de operación.
- **Proceso Realizado:**
  1. Consulta `pago_cuota` y `pago_cancelacion` vinculadas a las cuotas y usuarios.
  2. Muestra los váuchers, montos pagados, códigos de operación y analistas que validaron cada pago.
  3. Permite exportar la planilla completa a Excel o PDF.
- **Resultado Esperado:** Reporte financiero de ingresos por cobranzas.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-029
- **Evidencia de Implementación:** [AdministradorController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AdministradorController.cs#L3191-L3750).

---

### RF-032: Motor de Generación y Descarga de Reportes Institucionales
- **Código:** RF-032
- **Nombre:** Exportador asíncrono de reportes consolidados en Excel y PDF
- **Actor Responsable:** Administrador
- **Módulo:** Reportería y Exportaciones
- **Datos de Entrada:** Tipo de reporte (Clientes, Créditos, Pagos, Mora), rango temporal.
- **Proceso Realizado:**
  1. `/Administrador/GenerarReporte` procesa la consulta en base de datos.
  2. Compila el documento binario (hoja de cálculo Excel OpenXML o documento PDF).
  3. Guarda el archivo en disco y registra la entrada en `reporte_generado` con nombre, fecha y ruta.
  4. La vista `/Administrador/Exportaciones` lista los reportes listos para descarga (`/Administrador/DescargarExportacion/{id}`).
- **Resultado Esperado:** Documento binario descargado correctamente en el cliente.
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-030
- **Evidencia de Implementación:** [AdministradorController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AdministradorController.cs#L779-L1050), [AdministradorController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AdministradorController.cs#L1438-L1650).

---

### RF-033: Centro de Notificaciones Masivas Basado en Plantillas
- **Código:** RF-033
- **Nombre:** Despacho de comunicados institucionales por correo electrónico
- **Actor Responsable:** Administrador
- **Módulo:** Notificaciones y Comunicaciones
- **Datos de Entrada:** `idPlantilla` o asunto y cuerpo personalizado, grupo de destinatarios.
- **Proceso Realizado:**
  1. Recupera la plantilla de `plantilla_notificacion`.
  2. Filtra la lista de destinatarios (ej. clientes con cuotas en mora).
  3. Despacha los correos a través de `EmailService`.
  4. Registra el evento en `notificacion_admin`.
- **Resultado Esperado:** Correos despachados y traza administrativa registrada.
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-031
- **Evidencia de Implementación:** [AdministradorController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AdministradorController.cs#L1172-L1280).

---

### RF-034: Mensajería en Tiempo Real Analista-Administrador vía SignalR Hub
- **Código:** RF-034
- **Nombre:** Canal WebSocket de asistencia técnica y soporte operativo
- **Actor Responsable:** Analista / Administrador
- **Módulo:** Mesa de Ayuda y Soporte Interno
- **Datos de Entrada:** Mensaje de texto, identificador de usuario, conexión WebSocket a `/chatAnalistaHub`.
- **Proceso Realizado:**
  1. `ChatAnalistaHub` valida que el usuario pertenezca al rol `Analista` o `Administrador` (`[Authorize(Roles = "Analista,Administrador")]`).
  2. Al enviar un mensaje, el Hub invoca el método correspondiente retransmitiendo la carga a los clientes conectados.
  3. Persiste cada mensaje en la tabla `mensaje_admin_analista`.
  4. Permite confirmar y cerrar solicitudes de soporte en `solicitud_soporte`.
- **Resultado Esperado:** Mensajería instantánea bidireccional y registro de auditoría.
- **Reglas de Negocio:**
  - Los clientes tienen vetado el acceso a este Hub (HTTP 401/403).
- **Prioridad:** Media
- **Historia de Usuario Relacionada:** HU-024, HU-032
- **Evidencia de Implementación:** [ChatAnalistaHub.cs](file:///d:/TrabajoCredito/trabajo/Hub/ChatAnalistaHub.cs), [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L593-L596), [AdministradorController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AdministradorController.cs#L136-L160).

---

### RF-035: Cierre Seguro de Sesión y Revocación de Autenticación
- **Código:** RF-035
- **Nombre:** Invalidación de cookies de autenticación y destrucción de sesión
- **Actor Responsable:** Usuario Autenticado
- **Módulo:** Autenticación y Control de Acceso
- **Datos de Entrada:** Petición GET o POST a `/Login/CerrarSesion`.
- **Proceso Realizado:**
  1. Invoca `HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme)`.
  2. Limpia todos los elementos almacenados en la sesión mediante `HttpContext.Session.Clear()`.
  3. Expira la cookie de autenticación del navegador.
  4. Redirige a la pantalla pública `/Login/PantallaPrincipal`.
- **Resultado Esperado:** Sesión completamente cerrada y tokens eliminados.
- **Prioridad:** Alta
- **Historia de Usuario Relacionada:** HU-003
- **Evidencia de Implementación:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs), [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L328-L330).
