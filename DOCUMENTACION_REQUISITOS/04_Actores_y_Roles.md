# DOCUMENTO 04: MODELO DE ACTORES Y ROLES (RBAC)
## SISTEMA DE GESTIÓN CREDITICIA Y EVALUACIÓN BIOMÉTRICA CREDIPLUS

---

## 1. INTRODUCCIÓN

Este documento define los actores y roles que interactúan con **CrediPlus**, especificando sus responsabilidades, permisos granulares, módulos permitidos y mecanismos de control de acceso basados en roles (RBAC) implementados en el código fuente.

---

## 2. MATRIZ GENERAL DE ROLES Y PRIVILEGIOS

| Actor / Rol | Tipo de Acceso | Mecanismo de Autenticación | Control de Acceso ASP.NET Core |
| :--- | :--- | :--- | :--- |
| **ACT-001: Invitado / Prospecto** | Público | Sin autenticación (anónimo) | `[AllowAnonymous]` |
| **ACT-002: Cliente** | Privado (Portal Cliente) | DNI + Contraseña + Biometría de Voz (MFA) u OTP | `[Authorize(Roles = "Cliente")]` |
| **ACT-003: Analista de Crédito** | Operativo (Mesa de Evaluación) | DNI + Contraseña + (OTP / 2FA opcional) | `[Authorize(Roles = "Analista")]` |
| **ACT-004: Administrador** | Estratégico (Gestión Global) | DNI + Contraseña + Verificación de Seguridad | `[Authorize(Roles = "Administrador")]` |
| **ACT-005: Motor de Sistema** | Interno / Asíncrono | Procesamiento interno en segundo plano | Inyección de Dependencias (DI) |

---

## 3. DEFINICIÓN DETALLADA DE ACTORES

### ACT-001: Usuario Invitado / Prospecto
- **Código:** ACT-001
- **Nombre:** Usuario Invitado / Prospecto Financiero
- **Descripción:** Persona que navega por el sitio web institucional sin haberse autenticado o que se encuentra en proceso de crear su cuenta o recuperar sus credenciales.
- **Responsabilidades:**
  - Explorar las opciones de financiamiento y testimonios en la página principal.
  - Utilizar el simulador de cuotas preliminar.
  - Proporcionar datos fidedignos de identidad (DNI, nombres, celular, correo) durante el registro.
  - Verificar la recepción de códigos OTP en su correo electrónico.
- **Permisos Asignados:**
  - Acceso de solo lectura a la página principal (`/Login/PantallaPrincipal`).
  - Acceso de solo lectura a la sección de preguntas frecuentes (`/Login/PreguntasFrecuentes`).
  - Acceso y uso del simulador de crédito (`/Login/SimuladorCredito`).
  - Envío de formulario de registro (`/Login/Registro`).
  - Envío de credenciales de inicio de sesión (`/Login/IniciarSesion`).
  - Solicitud de recuperación de contraseña (`/Login/OlvideContrasena`).
- **Módulos Disponibles:**
  - M01: Portal Público y Simulación Preliminar.
  - M02: Registro y Onboarding.
  - M03: Autenticación Primaria y Recuperación.

---

### ACT-002: Cliente Registrado
- **Código:** ACT-002
- **Nombre:** Cliente / Deudor de Crédito
- **Descripción:** Usuario debidamente registrado y autenticado en la plataforma con rol `Cliente`, facultado para solicitar financiamiento, gestionar sus créditos y amortizar sus cuotas.
- **Responsabilidades:**
  - Proporcionar información verídica sobre sus ingresos, gastos y situación crediticia.
  - Registrar y mantener actualizado su patrón biométrico vocal como segundo factor de autenticación.
  - Cumplir puntualmente con el calendario de pagos de las cuotas aprobadas.
  - Subir váuchers de pago bancarios legibles y legítimos.
  - Gestionar oportunamente sus solicitudes y comunicarse con el analista en caso de observaciones.
- **Permisos Asignados:**
  - Visualización del resumen de estado de crédito en `/Login/DashboardCliente`.
  - Creación y envío de solicitudes de préstamo en `/Login/SolicitarCredito`.
  - Consulta y seguimiento de sus propias solicitudes en `/Login/MisSolicitudes`.
  - Edición de monto y plazo mientras la solicitud esté en `"En Evaluación"` (`/Login/EditarSolicitud`).
  - Desistimiento y cancelación de solicitudes en evaluación (`/Login/CancelarEvaluacion`).
  - Consulta de cuotas y fechas de vencimiento en `/Login/PagosPendientes`.
  - Carga de comprobantes de pago de cuotas individuales (`/Login/RegistrarPagoCuota`).
  - Liquidación total anticipada de deuda (`/Login/RegistrarCancelacion`).
  - Descarga y visualización de cronogramas oficiales (`/Login/EnviarCronograma`).
  - Chat bidireccional y envío de adjuntos con el analista (`/Login/EnviarMensaje`).
  - Actualización de perfil personal con validación OTP (`/Login/PerfilPersonal`).
  - Calificación del servicio (`/Login/GuardarResena`).
  - Vinculación de dispositivo Authenticator móvil (`/Login/VincularDispositivoAuthenticator`).
- **Módulos Disponibles:**
  - M04: Portal del Cliente (Dashboard).
  - M05: Solicitudes de Crédito del Cliente.
  - M06: Cobranzas y Pagos del Cliente.
  - M07: Mensajería Cliente-Analista.
  - M08: Gestión de Perfil y Configuración del Cliente.

---

### ACT-003: Analista de Crédito
- **Código:** ACT-003
- **Nombre:** Analista de Riesgo Crediticio y Cobranzas
- **Descripción:** Profesional financiero responsable de la evaluación técnica de los expedientes de crédito, verificación de comprobantes de sustento, dictamen de aprobación o rechazo, conciliación de pagos de cuotas y atención al cliente.
- **Responsabilidades:**
  - Revisar y evaluar minuciosamente cada solicitud de crédito asignada a su bandeja.
  - Validar la consistencia de los ingresos, capacidad de pago y reporte crediticio externo del solicitante.
  - Dictaminar de manera fundamentada la aprobación, rechazo o contrapropuesta de cada crédito.
  - Revisar y conciliar los váuchers de pago cargados por los clientes en `/Analista/GestionDePago`.
  - Responder oportunamente las dudas y consultas de los clientes a través del chat de la solicitud.
  - Monitorear las alertas operativas de cuotas en mora y riesgo crediticio.
- **Permisos Asignados:**
  - Acceso al dashboard operativo en `/Analista/ProgramaAnalista`.
  - Consulta de la bandeja de solicitudes pendientes en `/Analista/SolicitudesPendientes`.
  - Inspección integral del expediente y ejecución del motor de scoring en `/Analista/VerSolicitud/{id}`.
  - Aprobación formal de créditos y emisión de cuotas (`/Analista/AprobarSolicitud`).
  - Rechazo motivado de créditos (`/Analista/RechazarSolicitud`).
  - Emisión de contrapropuestas crediticias (`/Analista/EnviarEvaluacion`).
  - Conciliación de pagos: aprobación de váuchers (`/Analista/AprobarPagoCuota`) y rechazo fundamentado (`/Analista/RechazarPagoCuota`).
  - Resolución de trámites de cancelación voluntaria (`/Analista/ProcesarDecisionCancelacion`).
  - Exportación de cronogramas en PDF y Excel (`/Analista/CronogramaEvaluacionPdf`, `CronogramaEvaluacionExcel`).
  - Consulta y gestión del calendario de revisiones (`/Analista/CalendarioRevisiones`).
  - Monitoreo de alertas operativas (`/Analista/AlertasNotificaciones`).
  - Consulta de políticas y matrices de riesgo (`/Analista/PoliticasRiesgo`).
  - Monitoreo de calificaciones recibidas (`/Analista/CalificacionesServicio`).
  - Soporte interno en tiempo real con administradores vía SignalR (`/Analista/ContactarSoporte` y `/chatAnalistaHub`).
- **Módulos Disponibles:**
  - M09: Mesa de Evaluación Crediticia.
  - M10: Conciliación y Validación de Pagos.
  - M11: Gestión de Cancelaciones y Auditoría.
  - M12: Monitoreo, Alertas y Agenda del Analista.
  - M13: Mesa de Ayuda Analista-Administrador.

---

### ACT-004: Administrador del Sistema
- **Código:** ACT-004
- **Nombre:** Administrador General y Oficial de Control
- **Descripción:** Usuario de más alto nivel de privilegio en la organización, facultado para supervisar la totalidad de las operaciones crediticias, administrar usuarios analistas, gestionar clientes, emitir notificaciones institucionales y generar reportes financieros consolidados.
- **Responsabilidades:**
  - Garantizar la estabilidad, seguridad y continuidad operativa del sistema.
  - Supervisar el desempeño y volumen de colocación de los analistas de crédito.
  - Balancear la cartera reasignando solicitudes entre analistas ante contingencias o sobrecarga.
  - Controlar y conciliar la recaudación global de la cartera crediticia.
  - Generar y custodiar los reportes contables, financieros y de morosidad.
  - Atender las solicitudes de soporte técnico y funcional escaladas por los analistas.
- **Permisos Asignados:**
  - Acceso irrestricto al dashboard ejecutivo en `/Administrador/ProgramaAdministrador`.
  - Creación, edición, activación, desactivación y reemplazo de analistas (`/Administrador/Analistas`, `/Administrador/CrearReemplazarAnalista`, `/Administrador/ReemplazarAnalistaExistente`).
  - Supervisión, búsqueda, edición y desactivación de clientes (`/Administrador/Clientes`, `/Administrador/EditarClienteAdmin`, `/Administrador/EliminarClienteAdmin`).
  - Supervisión global de todas las solicitudes y cronogramas (`/Administrador/Creditos`, `/Administrador/CronogramaAdmin`).
  - Supervisión y auditoría global de pagos y váuchers (`/Administrador/Pagos`).
  - Motor de generación de reportes avanzados (`/Administrador/GenerarReportes`, `/Administrador/GenerarReporte`).
  - Repositorio y descarga de exportaciones generadas (`/Administrador/Exportaciones`, `/Administrador/DescargarExportacion/{id}`).
  - Emisión de notificaciones masivas por correo basadas en plantillas (`/Administrador/CentroNotificaciones`, `/Administrador/EnviarNotificacionAdmin`).
  - Atención de solicitudes de soporte vía WebSocket SignalR (`/chatAnalistaHub`, `/Administrador/ConfirmarSolicitudSoporte`).
  - Gestión de perfil administrativo (`/Administrador/PerfilAdministrador`).
- **Módulos Disponibles:**
  - M14: Dashboard Ejecutivo y Control Estratégico.
  - M15: Gestión de Analistas y Reasignación de Cartera.
  - M16: Gestión Global de Clientes y Créditos.
  - M17: Monitoreo Global de Pagos y Conciliación.
  - M18: Motor de Reportería y Exportaciones.
  - M19: Centro de Notificaciones y Comunicaciones.
  - M20: Soporte Interno y Mesa de Ayuda.

---

### ACT-005: Motor de Sistema y Procesos de Fondo
- **Código:** ACT-005
- **Nombre:** Motor Automatizado de Reglas y Servicios de Fondo
- **Descripción:** Conjunto de componentes lógicos y servicios que operan de forma automatizada dentro de la arquitectura ASP.NET Core sin intervención manual directa.
- **Responsabilidades:**
  - Ejecutar la extracción de vectores neuronales de voz (`ServicioEmbeddingVoz`).
  - Verificar tokens anti-bot en Google reCAPTCHA v3 (`RecaptchaService`).
  - Calcular los ratios financieros y scoring crediticio (`ServicioEvaluacionCrediticia`).
  - Despachar correos electrónicos SMTP (`EmailService`).
  - Controlar los contadores de bloqueo temporal por fuerza bruta.
  - Validar la persistencia y expiración de cookies y sesiones.
- **Componentes Asociados:**
  - `ServicioEmbeddingVoz`, `ServicioEvaluacionCrediticia`, `EmailService`, `RecaptchaService`, `PasswordPolicyHelper`.
