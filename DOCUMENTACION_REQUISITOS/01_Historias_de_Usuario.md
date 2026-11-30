# DOCUMENTO 01: CATÁLOGO DE HISTORIAS DE USUARIO (HU)
## SISTEMA DE GESTIÓN CREDITICIA Y EVALUACIÓN BIOMÉTRICA CREDIPLUS

---

## 1. INTRODUCCIÓN

El presente catálogo recopila las Historias de Usuario correspondientes a las funcionalidades implementadas en el sistema **CrediPlus**, categorizadas por módulos y actores (Cliente, Analista de Crédito y Administrador). Cada historia sigue el estándar formal de especificación ágil, definiendo precondiciones, flujos principal y alternativo, postcondiciones y criterios de aceptación específicos y verificables en el código fuente.

---

## 2. HISTORIAS DE USUARIO: MÓDULO DE CLIENTE

### HU-001: Registro de Nuevo Cliente con Validación de DNI y Correo
- **Código:** HU-001
- **Nombre:** Registro de cuenta de cliente con verificación OTP
- **Actor:** Usuario Invitado / Prospecto
- **Módulo:** Autenticación y Onboarding de Clientes
- **Prioridad:** Alta
- **Descripción:**
  COMO usuario no registrado,
  QUIERO registrar mis datos personales, DNI, correo electrónico y contraseña con validación de código de seguridad,
  PARA crear una cuenta legítima en CrediPlus y postular a préstamos personales.
- **Precondiciones:**
  1. El usuario debe acceder a la ruta `/Login/Registro`.
  2. El DNI ingresado no debe estar registrado previamente en la tabla `usuario`.
  3. El correo debe ser válido y tener acceso activo a su bandeja de entrada.
- **Flujo Principal:**
  1. El usuario ingresa su DNI (8 dígitos), nombres, apellidos, teléfono, correo electrónico y contraseña.
  2. El usuario solicita el código de verificación al correo ingresado pulsando «Verificar Correo».
  3. El sistema genera un código OTP numérico de 6 dígitos con vigencia temporal y lo envía mediante `EmailService`.
  4. El usuario ingresa el código OTP recibido.
  5. El usuario resuelve la protección anti-bot y presiona «Registrate».
  6. El sistema valida el token de seguridad, verifica el código OTP, aplica hash a la contraseña (`PasswordPolicyHelper`) y almacena el registro en la tabla `usuario` con rol `Cliente` y `EstadoActivo = 1`.
- **Flujos Alternativos:**
  - *A1 (DNI inválido o duplicado):* Si el DNI no cumple con 8 dígitos numéricos o ya existe en la base de datos, el sistema rechaza el formulario y resalta el campo DNI.
  - *A2 (Contraseña no cumple política):* Si la contraseña carece de mayúsculas, minúsculas, números o caracteres especiales, el sistema muestra los requisitos incumplidos.
  - *A3 (Código OTP incorrecto o expirado):* El sistema informa que el código es inválido o caducó y no procede con la creación de la cuenta.
- **Postcondiciones:**
  - Usuario insertado en la tabla `usuario` con contraseña hasheada y rol `Cliente`.
- **Criterios de Aceptación:**
  - El DNI debe ser exactamente de 8 caracteres numéricos.
  - El sistema no permite el registro sin haber validado previamente el correo mediante OTP.
  - La contraseña no se almacena en texto plano en la base de datos.
  - La respuesta JSON contiene `{ ok: true, mensaje: "Registro exitoso" }`.

---

### HU-002: Registro y Vinculación Inicial de Biometría de Voz
- **Código:** HU-002
- **Nombre:** Captura y generación de embedding biométrico de voz
- **Actor:** Cliente
- **Módulo:** Seguridad y Autenticación Biométrica
- **Prioridad:** Alta
- **Descripción:**
  COMO cliente registrado,
  QUIERO grabar una muestra de voz repitiendo una frase de seguridad asignada,
  PARA que el sistema genere mi patrón biométrico vocal como segundo factor de autenticación.
- **Precondiciones:**
  1. El cliente debe estar en el proceso de registro o en la pantalla de inicio de sesión con registro de voz pendiente.
  2. Disponer de un micrófono funcional con permisos otorgados en el navegador.
- **Flujo Principal:**
  1. El sistema presenta una frase de seguridad asignada al usuario.
  2. El usuario presiona el botón «Grabar mi voz» y pronuncia la frase.
  3. El frontend graba el audio en formato WebM/WAV y lo transmite vía FormData a `/Login/RegistrarVozLogin`.
  4. El backend convierte el audio a WAV PCM a 16 kHz mono mediante FFmpeg.
  5. `ServicioEmbeddingVoz` extrae un vector de características (embedding) de 192 dimensiones flotantes utilizando el modelo de red neuronal ONNX ECAPA-TDNN.
  6. El sistema almacena el array de bytes del embedding en la columna `EmbeddingVoz` de la tabla `usuario` y marca `VozHabilitadaLogin = true`.
- **Flujos Alternativos:**
  - *A1 (Audio vacío o inaudible):* Si el archivo no contiene señal de audio suficiente, el sistema solicita repetir la grabación.
  - *A2 (Fallo de conversión):* Si el formato no es reconocido, el sistema informa del error técnico sin alterar la cuenta.
- **Postcondiciones:**
  - La columna `EmbeddingVoz` del usuario contiene 768 bytes (192 floats * 4 bytes).
- **Criterios de Aceptación:**
  - El embedding debe tener exactamente 192 dimensiones normalizadas.
  - El sistema confirma al usuario la correcta vinculación de su patrón vocal.

---

### HU-003: Inicio de Sesión mediante DNI y Contraseña con Protección Anti-Bot
- **Código:** HU-003
- **Nombre:** Autenticación primaria y control de intentos fallidos
- **Actor:** Usuario (Cliente, Analista, Administrador)
- **Módulo:** Autenticación y Control de Acceso
- **Prioridad:** Alta
- **Descripción:**
  COMO usuario del sistema,
  QUIERO ingresar mi DNI y contraseña en la pantalla de acceso,
  PARA acceder de manera segura a las funcionalidades asociadas a mi rol.
- **Precondiciones:**
  1. El usuario debe existir en la tabla `usuario` y encontrarse en estado activo (`EstadoActivo = 1`).
  2. El usuario no debe encontrarse en estado de bloqueo temporal por intentos fallidos.
- **Flujo Principal:**
  1. El usuario ingresa a `/Login/IniciarSesion`.
  2. El frontend ejecuta en segundo plano Google reCAPTCHA v3 con la acción `iniciar_sesion`.
  3. El usuario escribe su DNI, contraseña y pulsa «Iniciar sesión».
  4. El controlador `LoginController.IniciarSesion` verifica el token reCAPTCHA con `RecaptchaService`.
  5. Si el token es válido y la puntuación es superior o igual a 0.5, el backend valida las credenciales contra el hash de la base de datos.
  6. Si las credenciales son correctas, el sistema reinicia el contador de intentos fallidos y evalúa si el usuario requiere segundo factor biométrico o emite la cookie de autenticación.
- **Flujos Alternativos:**
  - *A1 (Contraseña o DNI erróneo):* El sistema descuenta un intento del contador (`IntentosFallidosActuales`). Muestra los intentos restantes (máximo 3).
  - *A2 (Tercer fallo consecutivo):* El sistema activa un bloqueo temporal de 60 segundos por DNI/IP. Toda petición durante este lapso es rechazada inmediatamente con `{ bloqueado: true, segundosRestantes: 60 }`.
  - *A3 (Token reCAPTCHA sospechoso o ausente):* La solicitud es rechazada antes de tocar la base de datos.
- **Postcondiciones:**
  - Si el usuario requiere voz, se preparan las variables de sesión `DniLoginPendiente` y `UsuarioIdLoginPendiente`.
  - Si el usuario no requiere segundo factor (o ya lo completó), se genera la cookie de autenticación con claims de rol (`Cliente`, `Analista`, `Administrador`).
- **Criterios de Aceptación:**
  - El bloqueo de 60 segundos debe persistir aunque se intente acceder desde otra pestaña o navegador.
  - Al vencer los 60 segundos, el contador de intentos se restablece a 3.

---

### HU-004: Autenticación Multifactor por Biometría de Voz
- **Código:** HU-004
- **Nombre:** Verificación vocal del hablante para inicio de sesión
- **Actor:** Cliente / Usuario con biometría activa
- **Módulo:** Autenticación y Seguridad Biométrica
- **Prioridad:** Alta
- **Descripción:**
  COMO cliente que superó el primer factor de contraseña,
  QUIERO pronunciar mi palabra o frase clave registrada frente al micrófono,
  PARA que el sistema reconozca mi voz y me conceda acceso a mi sesión.
- **Precondiciones:**
  1. Haber completado exitosamente la validación de DNI y contraseña en la misma sesión.
  2. Tener un embedding de voz previamente registrado en la tabla `usuario`.
- **Flujo Principal:**
  1. El sistema muestra la interfaz de verificación vocal con la frase clave esperada.
  2. El usuario presiona «Grabar mi voz» y pronuncia su frase.
  3. El audio es enviado a `/Login/VerificarVozLogin`.
  4. El backend extrae el embedding del audio entrante mediante `ServicioEmbeddingVoz`.
  5. Se calcula la similitud de coseno entre el embedding recibido y el embedding almacenado en base de datos.
  6. Si la similitud supera el umbral configurado (ej. 0.70) y la frase coincide, se emite la cookie de sesión definitiva con `ClaimsPrincipal`.
- **Flujos Alternativos:**
  - *A1 (Voz no coincide):* El sistema incrementa el contador de fallos de voz (máximo 3 intentos). Si se agotan los 3 intentos, se bloquea la autenticación vocal por 5 minutos y se ofrece la alternativa por correo electrónico.
  - *A2 (Acceso alternativo por OTP):* El usuario opta por presionar «Iniciar sesión con correo», invocando el flujo HU-005.
- **Postcondiciones:**
  - Sesión autenticada en el esquema de cookies de ASP.NET Core con expiración de 20 minutos (`SlidingExpiration = true`).
- **Criterios de Aceptación:**
  - Usuarios no autorizados o grabaciones de terceros con baja similitud son rechazadas.
  - Un audio nulo o corrupto no penaliza los intentos fallidos de voz.

---

### HU-005: Autenticación Alternativa mediante Código OTP por Correo Electrónico
- **Código:** HU-005
- **Nombre:** Fallback de autenticación por código de un solo uso
- **Actor:** Cliente
- **Módulo:** Autenticación y Control de Acceso
- **Prioridad:** Alta
- **Descripción:**
  COMO cliente que no puede utilizar su micrófono o falló la verificación de voz,
  QUIERO recibir un código de seguridad OTP en mi correo electrónico,
  PARA autenticarme y acceder a mi cuenta sin impedimentos técnicos.
- **Precondiciones:**
  1. El usuario debe haber superado la validación de DNI y contraseña.
  2. El usuario debe tener una sesión pendiente en `LoginController`.
- **Flujo Principal:**
  1. El usuario hace clic en «Iniciar sesión con correo».
  2. El endpoint `/Login/EnviarCodigoLogin` genera un OTP de 6 dígitos con vigencia de 5 minutos y lo envía a la dirección registrada del usuario.
  3. El usuario escribe el código en el modal de verificación.
  4. El endpoint `/Login/VerificarCodigoLogin` valida el código contra el valor almacenado en sesión.
  5. Si el código coincide y no ha vencido, se emite la cookie de autenticación y se redirige a `/Login/DashboardCliente`.
- **Postcondiciones:**
  - La sesión temporal se limpia y el usuario ingresa formalmente al sistema.
- **Criterios de Aceptación:**
  - El código caduca automáticamente tras 5 minutos.
  - Tras un uso exitoso, el OTP es destruido de la sesión para evitar reutilización.

---

### HU-006: Recuperación de Contraseña Olvidada con Enlace y Token Temporal
- **Código:** HU-006
- **Nombre:** Restablecimiento autónomo de contraseña
- **Actor:** Usuario Registrado
- **Módulo:** Gestión de Perfil y Seguridad
- **Prioridad:** Alta
- **Descripción:**
  COMO usuario que olvidó su contraseña,
  QUIERO ingresar mi DNI y correo registrado para recibir un código de restablecimiento,
  PARA cambiar mi contraseña y recuperar el acceso a la plataforma.
- **Precondiciones:**
  1. El DNI y correo deben corresponder a la misma cuenta activa en la tabla `usuario`.
- **Flujo Principal:**
  1. El usuario accede a `/Login/OlvideContrasena`.
  2. Ingresa su DNI y su correo electrónico.
  3. El frontend genera el token de Google reCAPTCHA v3 (`recuperar_clave`).
  4. El endpoint `/Login/SolicitarRecuperacion` valida el CAPTCHA y la correspondencia DNI-Correo en la base de datos.
  5. Se genera un token criptográfico único con vigencia de 15 minutos y se envía un enlace/código al correo del usuario.
  6. El usuario ingresa el código recibido en `/Login/VerificarCodigoRecuperacion`.
  7. El usuario escribe su nueva contraseña cumpliendo las políticas de seguridad.
  8. `/Login/CambiarContrasenaRecuperada` actualiza el hash de contraseña en `usuario` e invalida el token temporal.
- **Postcondiciones:**
  - Contraseña actualizada y sesiones anteriores revocadas.
- **Criterios de Aceptación:**
  - No se permite restablecer contraseña si el correo no coincide exactamente con el DNI en base de datos.
  - El token expira indefectiblemente después de 15 minutos.

---

### HU-007: Simulación de Crédito y Cálculo de Cronograma de Amortización
- **Código:** HU-007
- **Nombre:** Simulador financiero de cuotas y plazos
- **Actor:** Cliente / Prospecto
- **Módulo:** Portal del Cliente / Motor Financiero
- **Prioridad:** Media
- **Descripción:**
  COMO cliente interesado en un crédito,
  QUIERO ingresar un monto y número de meses en el simulador,
  PARA conocer la tasa de interés fija, el interés total y el valor exacto de la cuota mensual proyectada.
- **Precondiciones:**
  1. El monto debe ubicarse entre S/ 500.00 y S/ 50,000.00.
  2. El plazo debe ubicarse entre 3 y 36 meses.
- **Flujo Principal:**
  1. El usuario ingresa a `/Login/SimuladorCredito`.
  2. Ajusta el deslizador o campo de texto con el monto deseado y la cantidad de meses.
  3. El motor de cálculo aplica la fórmula institucional:
     - Interés Total = `Monto * 0.10` (10% fijo).
     - Monto Total a Pagar = `Monto + Interés Total`.
     - Cuota Mensual = `Monto Total a Pagar / Plazo en Meses`.
  4. La pantalla muestra la tabla interactiva de amortización mes a mes con fechas de vencimiento proyectadas.
- **Criterios de Aceptación:**
  - Los cálculos coinciden tanto en la interfaz JavaScript como en la lógica backend del evaluador.
  - El sistema impide valores negativos o montos fuera del rango de la política crediticia.

---

### HU-008: Solicitud Formal de Crédito Personal con Declaración Financiera
- **Código:** HU-008
- **Nombre:** Registro y envío de expediente de solicitud de préstamo
- **Actor:** Cliente autenticado
- **Módulo:** Solicitudes y Créditos
- **Prioridad:** Alta
- **Descripción:**
  COMO cliente con sesión iniciada,
  QUIERO completar el formulario de solicitud con mis ingresos, ocupación, motivo del préstamo y comprobantes,
  PARA que un analista financiero evalúe mi expediente crediticio.
- **Precondiciones:**
  1. El usuario debe estar autenticado con rol `Cliente`.
  2. El cliente no debe tener créditos activos con cuotas en mora ni solicitudes en estado "En Evaluación" que bloqueen nuevas peticiones.
- **Flujo Principal:**
  1. El cliente accede a `/Login/SolicitarCredito`.
  2. Diligencia monto solicitado, plazo en meses, ingresos mensuales netos, gastos mensuales fijos, ocupación, empresa y motivo del crédito.
  3. Selecciona si posee otros créditos en el sistema financiero.
  4. Adjunta su sustento de ingresos (boleta de pago o recibo por honorarios en PDF/JPG/PNG).
  5. Presiona «Enviar Solicitud».
  6. El controlador `/Login/RegistrarSolicitudCredito` valida los datos, guarda la entidad en `solicitud_credito` con estado `"En Evaluación"` y registra el evento inicial en `historial_estado`.
- **Flujos Alternativos:**
  - *A1 (Solicitud bloqueada por crédito activo impago):* El sistema informa que ya cuenta con un crédito vigente y deniega la creación.
  - *A2 (Archivo adjunto supera límite de tamaño):* El sistema rechaza archivos mayores a 5 MB o formatos no permitidos.
- **Postcondiciones:**
  - Registro creado en `solicitud_credito` con estado `"En Evaluación"`, asociado al `Id` del cliente.
  - Registro de auditoría en `historial_estado` con `Responsable = "Cliente"`.
- **Criterios de Aceptación:**
  - El monto mínimo es S/ 500.00 y el máximo S/ 50,000.00.
  - Se genera un identificador único de solicitud para trazabilidad.

---

### HU-009: Seguimiento en Tiempo Real del Estado de Solicitudes
- **Código:** HU-009
- **Nombre:** Bandeja de consulta de solicitudes del cliente
- **Actor:** Cliente
- **Módulo:** Portal del Cliente / Solicitudes
- **Prioridad:** Alta
- **Descripción:**
  COMO cliente solicitante,
  QUIERO consultar el listado de mis solicitudes en `/Login/MisSolicitudes`,
  PARA conocer en tiempo real si están en evaluación, aprobadas, observadas, rechazadas o canceladas.
- **Precondiciones:**
  1. El cliente debe estar autenticado.
- **Flujo Principal:**
  1. El cliente navega a `/Login/MisSolicitudes`.
  2. El sistema recupera todas las solicitudes vinculadas exclusivamente al `Id` del cliente autenticado (protección Anti-IDOR).
  3. Muestra tarjetas con monto, plazo, fecha de postulación, estado actual y botones contextuales (Ver detalles, Descargar cronograma, Desistir).
- **Criterios de Aceptación:**
  - Un cliente jamás puede visualizar solicitudes pertenecientes a otro usuario.
  - Los estados se reflejan con indicadores de color diferenciados.

---

### HU-010: Desistimiento y Cancelación Voluntaria de Solicitud en Evaluación
- **Código:** HU-010
- **Nombre:** Cancelación de solicitud por parte del cliente
- **Actor:** Cliente
- **Módulo:** Solicitudes y Créditos
- **Prioridad:** Media
- **Descripción:**
  COMO cliente que tiene una solicitud en estado de evaluación,
  QUIERO solicitar la cancelación o desistimiento de mi trámite indicando un motivo,
  PARA no continuar con el proceso de endeudamiento.
- **Precondiciones:**
  1. La solicitud debe pertenecer al cliente autenticado.
  2. La solicitud debe encontrarse estrictamente en estado `"En Evaluación"`.
- **Flujo Principal:**
  1. Desde `MisSolicitudes`, el cliente pulsa «Cancelar solicitud».
  2. Escribe el motivo del desistimiento (mínimo 5 caracteres).
  3. Envía la petición a `/Login/CancelarEvaluacion`.
  4. El sistema actualiza el estado a `"Cancelado"`, registra la solicitud en `cancelacion_evaluacion` y almacena la traza en `historial_estado` conservando todas las entidades financieras intactas.
- **Criterios de Aceptación:**
  - No se permite cancelar solicitudes en estado `"Aprobado"` o `"Rechazado"`.
  - La operación es idempotente: reintentos devuelven respuesta afirmativa sin duplicar registros de auditoría.

---

### HU-011: Registro y Subida de Váucher de Pago de Cuota
- **Código:** HU-011
- **Nombre:** Pago de cuota individual mediante billeteras digitales o transferencia
- **Actor:** Cliente
- **Módulo:** Cobranzas y Pagos
- **Prioridad:** Alta
- **Descripción:**
  COMO cliente con crédito aprobado y cuotas pendientes,
  QUIERO registrar el pago de una cuota adjuntando la captura del comprobante bancario,
  PARA que el analista valide mi pago y mantenga mi crédito al día.
- **Precondiciones:**
  1. Existir un crédito en estado `"Aprobado"` con cuotas en estado `"Pendiente"` o `"Vencido"`.
- **Flujo Principal:**
  1. El cliente ingresa a `/Login/PagosPendientes`.
  2. Selecciona la cuota a amortizar y pulsa «Pagar cuota».
  3. Selecciona el método de pago: Yape, Plin o Transferencia Bancaria (BCP, BBVA, Interbank).
  4. Ingresa el código de operación bancario y la fecha de pago.
  5. Adjunta el archivo del váucher de pago (`IFormFile`).
  6. Envía el formulario a `/Login/RegistrarPagoCuota`.
  7. El sistema almacena la imagen del comprobante en el servidor de forma segura, crea el registro en `pago_cuota` y cambia el estado de la cuota a `"En Revisión"`.
- **Flujos Alternativos:**
  - *A1 (Código de operación duplicado o vacío):* El sistema valida que el código no haya sido registrado previamente para evitar fraudes de doble cobro.
- **Postcondiciones:**
  - Cuota en estado `"En Revisión"` disponible en la bandeja del analista.
- **Criterios de Aceptación:**
  - Se valida el tipo MIME de la imagen y tamaño máximo.
  - La cuota no se marca como pagada inmediatamente, sino que queda supeditada a la validación del analista.

---

### HU-012: Liquidación Anticipada Total de Crédito (Cancelación Total)
- **Código:** HU-012
- **Nombre:** Pago anticipado de saldo insoluto de liquidación
- **Actor:** Cliente
- **Módulo:** Cobranzas y Pagos
- **Prioridad:** Alta
- **Descripción:**
  COMO cliente deudor,
  QUIERO liquidar el total de mi deuda pendiente en un solo pago,
  PARA cancelar definitivamente mi crédito y quedar libre de obligaciones financieras.
- **Precondiciones:**
  1. El cliente debe tener cuotas activas pendientes.
- **Flujo Principal:**
  1. En `/Login/PagosPendientes`, el cliente selecciona «Liquidación Total de Deuda».
  2. El sistema calcula en el backend el saldo real de liquidación sumando las cuotas no pagadas.
  3. El cliente adjunta el comprobante y el código de operación.
  4. Envía la solicitud a `/Login/RegistrarCancelacion`.
  5. El backend valida mediante control anti-tampering que el monto enviado coincida exactamente con el saldo liquidatorio calculado por el servidor.
  6. Se registra el pago en `pago_cancelacion` y el estado general pasa a `"Liquidación en Revisión"`.
- **Flujos Alternativos:**
  - *A1 (Manipulación de monto en el cliente / F12):* Si el cliente altera el valor monetario en el DOM, el backend detecta la discrepancia y rechaza la transacción por seguridad.
- **Criterios de Aceptación:**
  - Protección estricta contra adulteración de montos monetarios en el cliente.
  - Registro de auditoría financiero completo.

---

### HU-013: Chat de Soporte Contextualizado con el Analista Asignado
- **Código:** HU-013
- **Nombre:** Mensajería bidireccional sobre solicitudes de crédito
- **Actor:** Cliente
- **Módulo:** Mensajería y Soporte al Cliente
- **Prioridad:** Media
- **Descripción:**
  COMO cliente con dudas sobre mi expediente o pagos,
  QUIERO intercambiar mensajes y adjuntar imágenes dentro del modal de mi solicitud,
  PARA comunicarme directamente con el analista que atiende mi caso.
- **Precondiciones:**
  1. El cliente debe ser dueño de la solicitud (`Anti-IDOR`).
- **Flujo Principal:**
  1. En `MisSolicitudes`, el cliente abre el modal «Chat con Analista».
  2. El sistema recupera el historial de mensajes de la tabla `mensaje` filtrados por `Solicitud_Credito_Id_Solicitud`.
  3. El cliente redacta un mensaje, opcionalmente adjunta una imagen y presiona «Enviar».
  4. `/Login/EnviarMensaje` valida el token antifalsificación, guarda el mensaje en la tabla `mensaje` y lo hace visible para el analista.
- **Criterios de Aceptación:**
  - No se permite enviar mensajes vacíos ni acceder al chat de solicitudes ajenas.
  - Las imágenes adjuntas se protegen mediante el endpoint `/imagenesChat/{archivo}` con autorización basada en propiedad.

---

### HU-014: Actualización de Datos Personales con Validación OTP
- **Código:** HU-014
- **Nombre:** Modificación de perfil de cliente protegido con doble factor
- **Actor:** Cliente
- **Módulo:** Gestión de Perfil
- **Prioridad:** Media
- **Descripción:**
  COMO cliente registrado,
  QUIERO actualizar mi teléfono, dirección o correo electrónico en mi perfil,
  PARA mantener mi información de contacto al día de forma segura.
- **Precondiciones:**
  1. El usuario debe estar autenticado.
- **Flujo Principal:**
  1. El usuario ingresa a `/Login/PerfilPersonal`.
  2. Modifica los campos deseados.
  3. Solicita un código OTP al correo mediante `/Login/EnviarCodigoPerfil`.
  4. Ingresa el código recibido y confirma los cambios.
  5. El backend valida el OTP y actualiza la entidad `usuario`.
- **Criterios de Aceptación:**
  - La modificación no surte efecto si no se proporciona el código OTP válido.

---

## 3. HISTORIAS DE USUARIO: MÓDULO DE ANALISTA DE CRÉDITO

### HU-015: Dashboard Operativo y Monitoreo de KPIs del Analista
- **Código:** HU-015
- **Nombre:** Tablero de control de productividad y cartera asignada
- **Actor:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia
- **Prioridad:** Alta
- **Descripción:**
  COMO analista de crédito,
  QUIERO visualizar en `/Analista/ProgramaAnalista` mis métricas operativas de solicitudes pendientes, créditos aprobados, rechazados y montos colocados,
  PARA gestionar eficientemente mi carga de trabajo diaria.
- **Precondiciones:**
  1. Autenticación con rol `Analista`.
- **Flujo Principal:**
  1. El analista accede al sistema y es redirigido a `/Analista/ProgramaAnalista`.
  2. El sistema consulta las solicitudes asignadas al analista y calcula los KPIs operativos.
  3. Se muestran gráficos de distribución de estados y accesos directos a las solicitudes urgentes.
- **Criterios de Aceptación:**
  - Los datos reflejan únicamente la cartera asignada al analista en sesión.

---

### HU-016: Bandeja de Solicitudes Pendientes de Evaluación
- **Código:** HU-016
- **Nombre:** Gestión y priorización de expedientes crediticios en espera
- **Actor:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia
- **Prioridad:** Alta
- **Descripción:**
  COMO analista de crédito,
  QUIERO consultar la lista de solicitudes en estado "En Evaluación" con filtros y ordenamiento,
  PARA seleccionar las solicitudes que debo analizar.
- **Precondiciones:**
  1. Rol `Analista`.
- **Flujo Principal:**
  1. El analista accede a `/Analista/SolicitudesPendientes`.
  2. Visualiza la grilla con DNI del solicitante, nombre, monto, plazo, fecha de solicitud e ingreso declarado.
  3. Hace clic en «Evaluar» sobre una solicitud para abrir el expediente detallado.
- **Criterios de Aceptación:**
  - Se listan únicamente las solicitudes activas pendientes de resolución.

---

### HU-017: Evaluación Crediticia Integral y Cálculo de Ratios Financieros
- **Código:** HU-017
- **Nombre:** Análisis de riesgo, ratios DTI, capacidad de pago y scoring crediticio
- **Actor:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia / Motor de Riesgo
- **Prioridad:** Alta
- **Descripción:**
  COMO analista de crédito,
  QUIERO examinar en `/Analista/VerSolicitud/{id}` los ingresos, gastos, historial crediticio externo y ratios calculados,
  PARA emitir un juicio técnico fundamentado sobre la viabilidad del préstamo.
- **Precondiciones:**
  1. La solicitud debe existir y estar asignada al analista.
- **Flujo Principal:**
  1. El analista abre `/Analista/VerSolicitud/{id}`.
  2. El sistema invoca `IServicioEvaluacionCrediticia.Evaluar(...)` con los datos declarados y el historial crediticio registrado (`HISTORIAL_CREDITO`, `RESUMEN_CREDITICIO`).
  3. El sistema calcula:
     - Ingreso Neto = `Ingreso - Gastos`.
     - Capacidad de Pago Máxima (30% del ingreso).
     - Cuota Proyectada y Disponibilidad.
     - Nivel de Riesgo (Bajo, Medio, Alto, Crítico) y ángulo del tacómetro visual.
     - Detección de inconsistencias declarativas (si declaró no tener deudas pero registra créditos impagos).
  4. El analista revisa los comprobantes adjuntos y el historial de comportamiento previo.
- **Criterios de Aceptación:**
  - El motor de riesgo emite advertencias automáticas si la cuota supera la capacidad de pago.
  - La pantalla presenta el semáforo de riesgo con código de color unificado.

---

### HU-018: Aprobación Formal de Solicitud de Crédito y Generación de Cronograma
- **Código:** HU-018
- **Nombre:** Aprobación definitiva y estructuración de deuda
- **Actor:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia
- **Prioridad:** Alta
- **Descripción:**
  COMO analista de crédito,
  QUIERO aprobar una solicitud viable,
  PARA formalizar el préstamo y generar automáticamente el cronograma de cuotas exigible al cliente.
- **Precondiciones:**
  1. Solicitud en estado `"En Evaluación"`.
- **Flujo Principal:**
  1. En `VerSolicitud`, el analista selecciona «Aprobar Crédito».
  2. Puede opcionalmente confirmar la fecha del primer vencimiento.
  3. Presiona «Confirmar Aprobación» enviando la orden a `/Analista/AprobarSolicitud`.
  4. El sistema actualiza el estado de `solicitud_credito` a `"Aprobado"`.
  5. Inserta la cabecera en `cronograma` y genera las N cuotas mensuales en `cuota` con su respectivo capital, interés y fecha de vencimiento.
  6. Registra el evento en `historial_estado` con `Responsable = "Analista"`.
  7. Envía notificación por correo al cliente informando de la aprobación.
- **Criterios de Aceptación:**
  - La suma del capital de las cuotas generadas coincide exactamente con el monto aprobado más los intereses correspondientes.
  - La solicitud deja de estar disponible en la bandeja de pendientes.

---

### HU-019: Rechazo Motivado de Solicitud de Crédito
- **Código:** HU-019
- **Nombre:** Denegación de crédito con sustento técnico
- **Actor:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia
- **Prioridad:** Alta
- **Descripción:**
  COMO analista de crédito,
  QUIERO denegar una solicitud que supere los límites de riesgo admisibles indicando el motivo,
  PARA salvaguardar el capital de la institución y notificar al cliente el fundamento del rechazo.
- **Precondiciones:**
  1. Solicitud en estado `"En Evaluación"`.
- **Flujo Principal:**
  1. En `VerSolicitud`, el analista pulsa «Rechazar Solicitud».
  2. Selecciona o redacta el motivo formal del rechazo (ej. capacidad de pago insuficiente, deudas vencidas en central de riesgo).
  3. Envía a `/Analista/RechazarSolicitud`.
  4. El sistema actualiza `solicitud_credito` a `"Rechazado"`.
  5. Registra el motivo en `historial_estado`.
  6. Envía correo explicativo al cliente.
- **Criterios de Aceptación:**
  - Es obligatorio ingresar un motivo de rechazo.
  - No se permite modificar el estado de una solicitud previamente rechazada.

---

### HU-020: Emisión de Contrapropuesta Crediticia
- **Código:** HU-020
- **Nombre:** Propuesta alternativa de monto o plazo ajustado
- **Actor:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia
- **Prioridad:** Media
- **Descripción:**
  COMO analista de crédito,
  QUIERO proponer un monto menor o un plazo mayor cuando el monto solicitado exceda la capacidad de pago,
  PARA ofrecer una alternativa viable de financiamiento sin rechazar de plano al cliente.
- **Precondiciones:**
  1. Solicitud en estado `"En Evaluación"`.
- **Flujo Principal:**
  1. El analista ingresa a «Enviar Evaluación / Contrapropuesta».
  2. Define el monto propuesto y nuevo plazo sugerido.
  3. `/Analista/EnviarEvaluacion` registra la propuesta en la tabla `propuesta_credito`.
  4. La solicitud pasa a estado `"Observado"` o `"Con Propuesta"`.
  5. El cliente recibe notificación para aceptar o declinar la contraoferta en su panel.
- **Criterios de Aceptación:**
  - El monto contrapropuesto debe ser menor al solicitado originalmente.

---

### HU-021: Validación y Conciliación de Comprobantes de Pago de Cuotas
- **Código:** HU-021
- **Nombre:** Aprobación o rechazo de váuchers de cuotas
- **Actor:** Analista de Crédito
- **Módulo:** Cobranzas y Gestión de Pagos
- **Prioridad:** Alta
- **Descripción:**
  COMO analista de crédito,
  QUIERO revisar los pagos registrados por los clientes en `/Analista/GestionDePago`,
  PARA cotejar los comprobantes bancarios y marcar las cuotas como pagadas o rechazarlas si son inválidas.
- **Precondiciones:**
  1. Existir pagos registrados en estado `"En Revisión"` en `pago_cuota`.
- **Flujo Principal:**
  1. El analista accede a `/Analista/GestionDePago`.
  2. Inspecciona la imagen del váucher, el monto, la fecha y el código de operación.
  3. Si el váucher es legítimo, presiona «Aprobar Pago» (`/Analista/AprobarPagoCuota`):
     - La cuota pasa a estado `"Pagado"`.
     - Se actualiza la fecha real de pago.
     - Se envía confirmación al cliente.
  4. Si el comprobante es ilegible, fraudulento o el monto no corresponde, presiona «Rechazar Pago» (`/Analista/RechazarPagoCuota`):
     - Ingresa el motivo del rechazo.
     - La cuota regresa a estado `"Pendiente"` (o `"Vencido"`).
     - Se notifica al cliente para que reenvíe el comprobante correcto.
- **Criterios de Aceptación:**
  - Solo los analistas y administradores tienen acceso a conciliar pagos.
  - Al pagar la última cuota del cronograma, el crédito pasa automáticamente a estado `"Cancelado/Completado"`.

---

### HU-022: Gestión y Decisión sobre Cancelaciones Voluntarias de Clientes
- **Código:** HU-022
- **Nombre:** Aceptación o rechazo de desistimientos de solicitud
- **Actor:** Analista de Crédito
- **Módulo:** Auditoría y Cancelaciones
- **Prioridad:** Media
- **Descripción:**
  COMO analista de crédito,
  QUIERO procesar las solicitudes de cancelación enviadas por los clientes en `/Analista/HistorialEvaluaciones`,
  PARA cerrar administrativamente el expediente o denegar el desistimiento si ya fue desembolsado.
- **Precondiciones:**
  1. Solicitud con registro en `cancelacion_evaluacion`.
- **Flujo Principal:**
  1. El analista revisa los detalles en el modal de cancelación de `HistorialEvaluaciones`.
  2. Invoca `/Analista/ProcesarDecisionCancelacion` con `decision = "Aceptar"` o `"Rechazar"`.
  3. El sistema actualiza los registros de auditoría y notifica la resolución al solicitante.
- **Criterios de Aceptación:**
  - Cada decisión queda asentada con fecha, hora y responsable en `historial_estado`.

---

### HU-023: Exportación de Cronogramas a Formatos PDF y Excel
- **Código:** HU-023
- **Nombre:** Generación descargable de cronogramas para analistas
- **Actor:** Analista de Crédito
- **Módulo:** Mesa de Evaluación Crediticia / Reportería
- **Prioridad:** Media
- **Descripción:**
  COMO analista de crédito,
  QUIERO descargar el cronograma proyectado de una solicitud en PDF o Excel,
  PARA archivarlo en el expediente físico o remitirlo al cliente.
- **Precondiciones:**
  1. Solicitud con cronograma calculado.
- **Flujo Principal:**
  1. En `VerSolicitud`, el analista presiona «Exportar PDF» o «Exportar Excel».
  2. Los endpoints `/Analista/CronogramaEvaluacionPdf` o `/Analista/CronogramaEvaluacionExcel` generan dinámicamente el documento binario con cabeceras `application/pdf` o `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`.
- **Criterios de Aceptación:**
  - El archivo incluye desglose de cuotas, montos, amortización de capital, intereses y totales.

---

### HU-024: Comunicación y Soporte Interno con Administradores vía SignalR
- **Código:** HU-024
- **Nombre:** Mesa de ayuda en tiempo real Analista-Administrador
- **Actor:** Analista de Crédito
- **Módulo:** Mesa de Ayuda y Soporte Interno
- **Prioridad:** Media
- **Descripción:**
  COMO analista que requiere asistencia técnica o consulta operativa,
  QUIERO comunicarme mediante mensajería instantánea en `/Analista/ContactarSoporte`,
  PARA recibir soporte directo del equipo administrador sin salir de la plataforma.
- **Precondiciones:**
  1. Conexión WebSocket activa con el hub `/chatAnalistaHub`.
- **Flujo Principal:**
  1. El analista ingresa a `/Analista/ContactarSoporte`.
  2. El cliente SignalR se conecta a `ChatAnalistaHub`.
  3. El analista envía un mensaje; el hub lo retransmite al grupo de administradores en tiempo real y persiste la conversación en `mensaje_admin_analista`.
- **Criterios de Aceptación:**
  - La comunicación es en tiempo real sin recargar la página.
  - La conversación queda persistida para auditoría posterior.

---

## 4. HISTORIAS DE USUARIO: MÓDULO DE ADMINISTRADOR

### HU-025: Dashboard Ejecutivo de Cartera y KPIs Globales
- **Código:** HU-025
- **Nombre:** Monitoreo integral de colocaciones, mora y rentabilidad
- **Actor:** Administrador
- **Módulo:** Gestión Administrativa y Control Estratégico
- **Prioridad:** Alta
- **Descripción:**
  COMO administrador general de CrediPlus,
  QUIERO visualizar en `/Administrador/ProgramaAdministrador` el consolidado general de colocaciones, clientes activos, porcentaje de mora e ingresos percibidos por intereses,
  PARA tomar decisiones estratégicas sobre las políticas de crédito y cobranza.
- **Precondiciones:**
  1. Autenticación con rol `Administrador`.
- **Flujo Principal:**
  1. El administrador inicia sesión y accede a `/Administrador/ProgramaAdministrador`.
  2. El sistema calcula en tiempo real los totales de cartera:
     - Monto total colocado en créditos aprobados.
     - Monto total recaudado por pagos de cuotas.
     - Saldo pendiente por cobrar.
     - Tasa de morosidad (cuotas vencidas vs cuotas emitidas).
     - Desglose de analistas y su volumen de colocación.
  3. Presenta tablas y resúmenes ejecutivos.
- **Criterios de Aceptación:**
  - Los cálculos integran todos los registros de la base de datos sin distinción de analista.

---

### HU-026: Gestión Integral y Reasignación de Analistas de Crédito
- **Código:** HU-026
- **Nombre:** Administración de usuarios analistas y balanceo de cartera
- **Actor:** Administrador
- **Módulo:** Gestión de Analistas
- **Prioridad:** Alta
- **Descripción:**
  COMO administrador del sistema,
  QUIERO registrar nuevos analistas, modificar su estado (activo/inactivo) y reasignar solicitudes entre analistas,
  PARA balancear la carga de trabajo y asegurar la continuidad operativa del negocio.
- **Precondiciones:**
  1. Rol `Administrador`.
- **Flujo Principal:**
  1. El administrador accede a `/Administrador/Analistas`.
  2. Visualiza el listado de analistas con el número de solicitudes que tienen asignadas.
  3. Puede crear un nuevo analista mediante `/Administrador/CrearReemplazarAnalista` indicando DNI, nombre, correo y contraseña.
  4. En caso de cese o redistribución, utiliza `/Administrador/ReemplazarAnalistaExistente` para transferir en bloque las solicitudes de un analista saliente hacia un analista receptor.
- **Criterios de Aceptación:**
  - La reasignación de cartera actualiza la columna de asignación en `solicitud_credito` de forma transaccional.
  - No se permite eliminar analistas que posean trazas históricas; se aplica desactivación lógica (`EstadoActivo = 0`).

---

### HU-027: Administración y Supervisión de la Cartera de Clientes
- **Código:** HU-027
- **Nombre:** Búsqueda, edición y control de clientes registrados
- **Actor:** Administrador
- **Módulo:** Gestión de Clientes
- **Prioridad:** Alta
- **Descripción:**
  COMO administrador,
  QUIERO buscar, filtrar, editar datos y auditar el historial de cualquier cliente en `/Administrador/Clientes`,
  PARA gestionar la cartera de usuarios y resolver incidencias de cuentas.
- **Precondiciones:**
  1. Rol `Administrador`.
- **Flujo Principal:**
  1. El administrador ingresa a `/Administrador/Clientes`.
  2. Utiliza filtros por DNI, nombre, estado (Activo, Inactivo, Bloqueado) y paginación.
  3. Hace clic en editar para actualizar datos de contacto (`/Administrador/EditarClienteAdmin`).
  4. Si es necesario, desactiva la cuenta de un cliente mediante `/Administrador/EliminarClienteAdmin`.
  5. Puede exportar la lista completa a Excel o PDF.
- **Criterios de Aceptación:**
  - Las acciones administrativas se registran en `actividad_administrador`.

---

### HU-028: Supervisión Global de Solicitudes y Créditos
- **Código:** HU-028
- **Nombre:** Auditoría centralizada de solicitudes de préstamo
- **Actor:** Administrador
- **Módulo:** Gestión Global de Créditos
- **Prioridad:** Alta
- **Descripción:**
  COMO administrador,
  QUIERO revisar todas las solicitudes registradas en la plataforma con filtros avanzados de fecha y estado,
  PARA supervisar el cumplimiento de las políticas de aprobación y rechazo de los analistas.
- **Precondiciones:**
  1. Rol `Administrador`.
- **Flujo Principal:**
  1. El administrador accede a `/Administrador/Creditos`.
  2. Aplica filtros por estado (Todos, En Evaluación, Aprobado, Rechazado, Cancelado) o rango de fechas.
  3. Puede inspeccionar el cronograma oficial de cualquier crédito mediante `/Administrador/CronogramaAdmin`.
  4. Puede generar y descargar exportaciones en Excel o PDF de la cartera completa.
- **Criterios de Aceptación:**
  - Acceso irrestricto de solo lectura y auditoría a todas las solicitudes de la entidad.

---

### HU-029: Monitoreo Global y Conciliación Contable de Pagos
- **Código:** HU-029
- **Nombre:** Supervisión de recaudación y auditoría de váuchers
- **Actor:** Administrador
- **Módulo:** Conciliación Contable y Pagos
- **Prioridad:** Alta
- **Descripción:**
  COMO administrador financiero,
  QUIERO monitorear en `/Administrador/Pagos` todas las transacciones de pago registradas en la empresa,
  PARA cuadrar los ingresos de caja y conciliar las cuentas bancarias.
- **Precondiciones:**
  1. Rol `Administrador`.
- **Flujo Principal:**
  1. El administrador accede a `/Administrador/Pagos`.
  2. Filtra por estado del pago (Aprobado, En Revisión, Rechazado), método (Yape, Plin, Transferencia) y fechas.
  3. Visualiza los comprobantes, códigos de operación y analistas responsables de la conciliación.
  4. Exporta el consolidado financiero a través de `/Administrador/PagosExcel` o `/Administrador/PagosPdf`.
- **Criterios de Aceptación:**
  - Los reportes financieros incluyen sumatorias exactas de capital e intereses cobrados.

---

### HU-030: Motor Automatizado de Generación y Descarga de Reportes
- **Código:** HU-030
- **Nombre:** Generador institucional de reportes y exportaciones
- **Actor:** Administrador
- **Módulo:** Reportería y Exportaciones
- **Prioridad:** Media
- **Descripción:**
  COMO administrador,
  QUIERO programar y generar reportes analíticos personalizados en `/Administrador/GenerarReportes`,
  PARA consultar métricas históricas y descargar archivos en la sección `/Administrador/Exportaciones`.
- **Precondiciones:**
  1. Rol `Administrador`.
- **Flujo Principal:**
  1. El administrador selecciona el tipo de reporte (Clientes, Créditos, Pagos, Rendimiento de Analistas) y el rango temporal.
  2. El sistema procesa los datos y crea una entrada en `reporte_generado`.
  3. El archivo generado queda disponible en la bandeja `/Administrador/Exportaciones` para su descarga inmediata (`/Administrador/DescargarExportacion/{id}`) o eliminación (`/Administrador/EliminarExportacion/{id}`).
- **Criterios de Aceptación:**
  - La descarga de archivos valida la existencia física del archivo y el rol `Administrador`.

---

### HU-031: Centro de Emisión de Notificaciones Masivas y Plantillas
- **Código:** HU-031
- **Nombre:** Comunicaciones masivas por correo electrónico
- **Actor:** Administrador
- **Módulo:** Notificaciones y Comunicaciones
- **Prioridad:** Media
- **Descripción:**
  COMO administrador,
  QUIERO enviar comunicados, alertas de cobranza o avisos institucionales desde `/Administrador/CentroNotificaciones`,
  PARA mantener informados a los clientes o al equipo de analistas.
- **Precondiciones:**
  1. Rol `Administrador`.
- **Flujo Principal:**
  1. El administrador accede a `/Administrador/CentroNotificaciones`.
  2. Selecciona una plantilla predeterminada (`plantilla_notificacion`) o redacta un mensaje personalizado con asunto y cuerpo.
  3. Selecciona los destinatarios (todos los clientes, clientes con cuotas vencidas, analistas).
  4. `/Administrador/EnviarNotificacionAdmin` despacha los correos mediante `EmailService` y registra la traza en `notificacion_admin`.
- **Criterios de Aceptación:**
  - Registro de auditoría del remitente, asunto, fecha y cantidad de destinatarios.

---

### HU-032: Atención y Resolución de Solicitudes de Soporte vía SignalR
- **Código:** HU-032
- **Nombre:** Mesa de ayuda y resolución de incidencias con analistas
- **Actor:** Administrador
- **Módulo:** Mesa de Ayuda y Soporte Interno
- **Prioridad:** Media
- **Descripción:**
  COMO administrador de soporte,
  QUIERO recibir y responder los mensajes en tiempo real de los analistas que solicitan ayuda,
  PARA coordinar la resolución de problemas técnicos u operativos de créditos.
- **Precondiciones:**
  1. Conexión WebSocket al hub `/chatAnalistaHub`.
- **Flujo Principal:**
  1. El administrador visualiza las consultas entrantes de analistas.
  2. Responde en el hilo de conversación en tiempo real.
  3. Puede marcar la solicitud de soporte como resuelta mediante `/Administrador/ConfirmarSolicitudSoporte`.
- **Criterios de Aceptación:**
  - Sincronización instantánea de mensajes entre ambas partes.
