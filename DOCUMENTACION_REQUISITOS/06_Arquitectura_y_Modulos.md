# DOCUMENTO 06: ARQUITECTURA DEL SISTEMA Y DICCIONARIO DE MÓDULOS
## SISTEMA DE GESTIÓN CREDITICIA Y EVALUACIÓN BIOMÉTRICA CREDIPLUS

---

## 1. ARQUITECTURA GENERAL DEL SISTEMA

**CrediPlus** está construido sobre una arquitectura en capas basada en el patrón **Modelo-Vista-Controlador (MVC)** con ASP.NET Core 8.0, complementada con servicios desacoplados para lógica de negocio intensiva, inteligencia artificial para biometría de voz y comunicación en tiempo real mediante SignalR.

```mermaid
flowchart TD
    subgraph Cliente["Capa de Presentación (Frontend)"]
        UI_Web["Navegador Web (HTML5 / Bootstrap 5 / JS ES6+)"]
        UI_Audio["Web Audio API / MediaRecorder (Micrófono)"]
        UI_WS["Cliente SignalR WebSocket"]
        UI_Captcha["Google reCAPTCHA v3 API"]
    end

    subgraph Backend["Capa de Aplicación y Orquestación (ASP.NET Core 8 MVC)"]
        Middlewares["Pipeline de Middlewares (CSP, HSTS, Antiforgery, Cookies, Session)"]
        AuthSystem["Mecanismo de Autenticación y RBAC (Claims / Roles)"]
        Ctrl_Login["LoginController (7,983 líneas)"]
        Ctrl_Analista["AnalistaController (2,840 líneas)"]
        Ctrl_Admin["AdministradorController (4,960 líneas)"]
        Hub_Chat["SignalR Hub (ChatAnalistaHub)"]
    end

    subgraph Servicios["Capa de Negocio y Servicios Especializados"]
        Srv_Voz["ServicioEmbeddingVoz (ONNX ECAPA-TDNN + FFmpeg + NAudio)"]
        Srv_Riesgo["ServicioEvaluacionCrediticia (Scoring y Capacidad de Pago)"]
        Srv_Email["EmailService (MailKit / SMTP)"]
        Srv_Recaptcha["RecaptchaService (Google siteverify)"]
        Srv_Password["PasswordPolicyHelper (Complejidad y Hash)"]
        Srv_Time["PeruTimeHelper (Zona Horaria America/Lima)"]
    end

    subgraph Datos["Capa de Acceso a Datos y Persistencia"]
        EF_Context["UsuarioContext (Entity Framework Core 8 / Pomelo)"]
        MySQL_Aiven[("Base de Datos MySQL 8.4 (Aiven Cloud con SSL y Reintentos)")]
        Storage_Archivos["Almacenamiento Local (Váuchers / Sustentos / Audios)"]
    end

    UI_Web --> Middlewares
    UI_Audio --> Middlewares
    UI_WS --> Hub_Chat
    UI_Captcha --> Middlewares
    
    Middlewares --> AuthSystem
    AuthSystem --> Ctrl_Login
    AuthSystem --> Ctrl_Analista
    AuthSystem --> Ctrl_Admin

    Ctrl_Login --> Srv_Voz
    Ctrl_Login --> Srv_Riesgo
    Ctrl_Login --> Srv_Email
    Ctrl_Login --> Srv_Recaptcha
    Ctrl_Login --> Srv_Password
    Ctrl_Login --> EF_Context

    Ctrl_Analista --> Srv_Riesgo
    Ctrl_Analista --> Srv_Email
    Ctrl_Analista --> EF_Context
    Ctrl_Analista --> Hub_Chat

    Ctrl_Admin --> Srv_Email
    Ctrl_Admin --> EF_Context
    Ctrl_Admin --> Hub_Chat

    EF_Context --> MySQL_Aiven
    Ctrl_Login --> Storage_Archivos
    Ctrl_Analista --> Storage_Archivos
```

---

## 2. STACK TECNOLÓGICO Y DEPENDENCIAS

El proyecto está compilado sobre `.NET 8.0` (`net8.0`). Las dependencias exactas comprobadas en `trabajo.csproj` son:

| Paquete NuGet | Versión | Propósito en el Sistema |
| :--- | :--- | :--- |
| `Pomelo.EntityFrameworkCore.MySql` | 8.0.0 | Proveedor ORM oficial de Entity Framework Core para MySQL 8.4 en Aiven. |
| `Microsoft.EntityFrameworkCore.Tools` | 8.0.0 | Herramientas de soporte para migraciones y scaffolding. |
| `BCrypt.Net-Next` | 4.2.0 | Derivación criptográfica y verificación segura de contraseñas de usuarios. |
| `Microsoft.ML.OnnxRuntime` | 1.29.0 | Motor de inferencia en memoria para el modelo de voz `ecapa-speaker-v1.onnx`. |
| `Vosk` | 0.3.38 | Reconocimiento automático de voz (ASR) para validación acústica de palabras clave. |
| `NAudio` | 2.2.1 | Procesamiento, muestreo y manipulación de audio PCM mono a 16 kHz. |
| `Xabe.FFmpeg` / `Downloader` | 6.0.2 | Conversión asíncrona de formatos de audio (WebM/Opus a WAV). |
| `QuestPDF` | 2026.6.1 | Motor de generación declarativa de documentos PDF para reportes y cronogramas. |
| `ClosedXML` | 0.105.0 | Generación de hojas de cálculo Excel (`.xlsx`) en memoria sin depender de Office. |
| `MailKit` | 4.17.0 | Cliente SMTP seguro para despacho de códigos OTP y notificaciones crediticias. |
| `Fido2` / `Fido2.AspNet` | 4.0.1 | Librería para soporte de credenciales WebAuthn / FIDO2. |
| `FirebaseAdmin` / `FirebaseAuthentication` | 3.6.0 | Integraciones auxiliares para notificaciones push en dispositivos móviles. |
| `Twilio` / `Vonage` | 7.14 / 8.35 | SDKs para despacho de mensajería SMS y telefonía. |

---

## 3. BASE DE DATOS Y MODELO RELACIONAL (24 TABLAS)

La persistencia opera en **MySQL 8.4 administrado en Aiven Cloud**, estructurada en 24 tablas mapeadas en [UsuarioContext.cs](file:///d:/TrabajoCredito/trabajo/Models/UsuarioContext.cs):

```mermaid
erDiagram
    usuario ||--o{ solicitud_credito : "postula"
    usuario ||--o{ comentario_cliente : "escribe"
    usuario ||--o{ autenticador_dispositivo : "vincula"
    usuario ||--o{ actividad_administrador : "audita"
    
    solicitud_credito ||--o| perfil_financiero : "contiene"
    solicitud_credito ||--o| cronograma : "genera"
    solicitud_credito ||--o{ cuota : "desglosa"
    solicitud_credito ||--o{ mensaje : "contextualiza"
    solicitud_credito ||--o{ historial_estado : "registra_traza"
    solicitud_credito ||--o| cancelacion_evaluacion : "tramita"
    solicitud_credito ||--o| pago_cancelacion : "liquida"
    solicitud_credito ||--o{ propuesta_credito : "recibe"
    
    cuota ||--o{ pago_cuota : "recibe_pagos"
    
    usuario ||--o{ mensaje_admin_analista : "envia_recibe"
    usuario ||--o{ solicitud_soporte : "reporta"
    usuario ||--o{ notificacion_admin : "recibe_avisos"
```

### Diccionario de Tablas Principales:
1. `usuario`: Cuentas de usuario. Columnas: `Id`, `Dni`, `Nombres`, `Apellidos`, `Telefono`, `Correo`, `Clave` (hash), `Rol` (`Cliente`, `Analista`, `Administrador`), `EstadoActivo`, `EmbeddingVoz` (varbinary/blob de 768 bytes), `FraseVoz`, `VozHabilitadaLogin`, `FechaRegistro`.
2. `solicitud_credito`: Expedientes de crédito. Columnas: `Id_Solicitud`, `Monto`, `Plazo`, `Ingreso_Mensual`, `Gastos_Mensuales`, `Ocupacion`, `Empresa_Laboral`, `Motivo`, `Estado` (`En Evaluación`, `Aprobado`, `Observado`, `Rechazado`, `Cancelado`), `Fecha_Solicitud`, `Usuario_Id_Usuario`, `Id_AnalistaAsignado`.
3. `cronograma`: Maestro del plan de pagos. Columnas: `Id_Cronograma`, `Monto_Total`, `Interes_Total`, `Numero_Cuotas`, `Fecha_Generacion`, `Solicitud_Credito_Id_Solicitud`.
4. `cuota`: Detalle de cuotas individuales. Columnas: `Id_Cuota`, `Numero_Cuota`, `Monto_Cuota`, `Monto_Capital`, `Monto_Interes`, `Fecha_Vencimiento`, `Estado` (`Pendiente`, `En Revisión`, `Pagado`, `Vencido`), `Cronograma_Id_Cronograma`.
5. `pago_cuota`: Transacciones de amortización de cuotas. Columnas: `Id_PagoCuota`, `Cuota_Id_Cuota`, `MetodoPago` (`Yape`, `Plin`, `Transferencia`), `CodigoOperacion`, `EntidadPago`, `FechaPago`, `ComprobanteUrl`, `Estado` (`En Revisión`, `Aprobado`, `Rechazado`), `MotivoRechazo`.
6. `pago_cancelacion`: Transacciones de liquidación anticipada total. Columnas: `Id_PagoCancelacion`, `Solicitud_Credito_Id_Solicitud`, `MontoCancelacion`, `CodigoOperacion`, `FechaPago`, `ComprobanteUrl`, `Estado`.
7. `perfil_financiero`: Ratios crediticios calculados. Columnas: `Id_Perfil`, `Capacidad_Pago`, `Disponible_Prestamo`, `Ratio_DTI`, `Clasificacion_Riesgo`, `Solicitud_Credito_Id_Solicitud`.
8. `evaluacion_riesgo`: Bitácora técnica de evaluación algorítmica del analista.
9. `historial_estado`: Pista de auditoría inmutable de cambios de estado de solicitudes con responsable, fecha y motivo.
10. `historial_crediticio` y `resumen_crediticio`: Carga de antecedentes crediticios de centrales de riesgo (bancos, deudas activas, vencidas).
11. `mensaje`: Conversaciones bidireccionales entre el cliente y el analista sobre solicitudes.
12. `cancelacion_evaluacion`: Registro formal de solicitudes de desistimiento emitidas por clientes.
13. `propuesta_credito`: Contrapropuestas de monto o plazo generadas por analistas.
14. `reporte_generado`: Catálogo de documentos PDF/Excel exportados en el servidor.
15. `mensaje_admin_analista` y `solicitud_soporte`: Mensajería instantánea interna entre analistas y administradores.
16. `notificacion_admin` y `plantilla_notificacion`: Comunicados masivos e institucionales por correo.
17. `autenticador_dispositivo` y `autenticador_solicitud`: Vinculación de dispositivos para la app móvil CrediPlus Authenticator.
18. `comentario_cliente`: Reseñas, estrellas (1-5) y testimonios de clientes.

---

## 4. DICCIONARIO EXHAUSTIVO DE MÓDULOS DEL SISTEMA

### Módulo 01: Onboarding y Registro de Clientes
- **Objetivo:** Permitir a nuevos usuarios crear una cuenta validando su identidad de forma segura.
- **Funcionalidad Principal:** Formulario de registro con verificación previa de correo por OTP y validación de complejidad de contraseña.
- **Usuarios con Acceso:** Invitados / Prospectos.
- **Operaciones:** Validación de DNI, envío de OTP (`/Login/EnviarCodigo`), validación de OTP (`/Login/ConfirmarCodigoRegistro`), registro (`/Login/Registro`).
- **Pantallas:** `Views/Login/Registro.cshtml`.
- **Controladores:** `LoginController.cs`.
- **Servicios:** `UsuariService`, `EmailService`, `PasswordPolicyHelper`.
- **Tablas:** `usuario`.
- **Dependencias:** Módulo 02 (Biometría), Módulo 03 (Autenticación).

---

### Módulo 02: Seguridad y Autenticación Biométrica de Voz
- **Objetivo:** Proveer un segundo factor de autenticación robusto basado en características acústicas únicas del cliente.
- **Funcionalidad Principal:** Captura de voz, conversión a WAV 16 kHz y extracción de embedding neuronal de 192 dimensiones para comparación biométrica por similitud de coseno.
- **Usuarios con Acceso:** Clientes.
- **Operaciones:** Registro de voz (`/Login/RegistrarVozLogin`), verificación de voz (`/Login/VerificarVozLogin`), renovación de voz con OTP (`/Login/RenovarVozLogin`).
- **Pantallas:** Modales en `Views/Login/IniciarSesion.cshtml`, `Views/Login/Registro.cshtml`.
- **Controladores:** `LoginController.cs`.
- **Servicios:** `ServicioEmbeddingVoz` (ONNX ECAPA-TDNN, FFmpeg, NAudio, Vosk).
- **Tablas:** `usuario` (columnas `EmbeddingVoz`, `FraseVoz`, `VozHabilitadaLogin`).
- **Dependencias:** Módulo 03 (Autenticación Primaria).

---

### Módulo 03: Autenticación Primaria y Control de Acceso
- **Objetivo:** Gestionar el acceso seguro al sistema según el rol del usuario, mitigando bots y ataques de fuerza bruta.
- **Funcionalidad Principal:** Verificación de credenciales con DNI y contraseña hasheada, análisis anti-bot reCAPTCHA v3, control de 3 intentos fallidos y bloqueo temporal de 60 segundos.
- **Usuarios con Acceso:** Clientes, Analistas, Administradores.
- **Operaciones:** `IniciarSesion` (GET/POST), `CerrarSesion`, `AccesoDenegado`.
- **Pantallas:** `Views/Login/IniciarSesion.cshtml`, `Views/Login/AccesoDenegado.cshtml`.
- **Controladores:** `LoginController.cs`.
- **Servicios:** `RecaptchaService`, `UsuariService`.
- **Tablas:** `usuario`.
- **Dependencias:** Módulo 01, Módulo 02.

---

### Módulo 04: Recuperación Autónoma de Contraseña
- **Objetivo:** Permitir a usuarios que olvidaron su clave restablecerla sin asistencia técnica manual.
- **Funcionalidad Principal:** Validación de DNI y correo registrado, emisión de token criptográfico temporal (15 min) y cambio de clave con políticas de complejidad.
- **Usuarios con Acceso:** Todos los usuarios registrados.
- **Operaciones:** `OlvideContrasena`, `SolicitarRecuperacion`, `VerificarCodigoRecuperacion`, `CambiarContrasenaRecuperada`.
- **Pantallas:** `Views/Login/OlvideContrasena.cshtml`.
- **Controladores:** `LoginController.cs`.
- **Servicios:** `EmailService`, `RecaptchaService`, `PasswordPolicyHelper`.
- **Tablas:** `usuario`.
- **Dependencias:** Módulo 03.

---

### Módulo 05: Simulador Financiero y Cotizador
- **Objetivo:** Brindar a los prospectos y clientes una herramienta transparente para calcular cuotas antes de postular.
- **Funcionalidad Principal:** Simulación interactiva con tasa de interés fija del 10% y generación de tabla de amortización preliminar.
- **Usuarios con Acceso:** Invitados y Clientes.
- **Operaciones:** `SimuladorCredito`.
- **Pantallas:** `Views/Login/SimuladorCredito.cshtml`.
- **Controladores:** `LoginController.cs`.
- **Servicios:** `ServicioEvaluacionCrediticia.cs`.
- **Tablas:** N/A (cálculo en memoria).
- **Dependencias:** Módulo 06.

---

### Módulo 06: Solicitud y Postulación de Créditos (Cliente)
- **Objetivo:** Capturar la información socioeconómica y sustentos del cliente para la evaluación crediticia.
- **Funcionalidad Principal:** Formulario de solicitud con monto, plazo, ingresos, gastos y subida de archivos adjuntos.
- **Usuarios con Acceso:** Clientes autenticados.
- **Operaciones:** `SolicitarCredito` (GET), `RegistrarSolicitudCredito` (POST), `MisSolicitudes`, `EditarSolicitud`, `CancelarEvaluacion`.
- **Pantallas:** `Views/Login/SolicitarCredito.cshtml`, `Views/Login/MisSolicitudes.cshtml`.
- **Controladores:** `LoginController.cs`.
- **Servicios:** N/A.
- **Tablas:** `solicitud_credito`, `historial_estado`, `cancelacion_evaluacion`.
- **Dependencias:** Módulo 07, Módulo 09.

---

### Módulo 07: Cobranzas y Pagos del Cliente
- **Objetivo:** Facilitar la amortización de cuotas y liquidación anticipada de créditos.
- **Funcionalidad Principal:** Visualización de cuotas pendientes, subida de váuchers Yape/Plin/Transferencia y liquidación total con protección anti-tampering.
- **Usuarios con Acceso:** Clientes autenticados con créditos aprobados.
- **Operaciones:** `PagosPendientes`, `RegistrarPagoCuota`, `RegistrarCancelacion`, `EnviarCronograma`.
- **Pantallas:** `Views/Login/PagosPendientes.cshtml`.
- **Controladores:** `LoginController.cs`.
- **Servicios:** N/A.
- **Tablas:** `cuota`, `pago_cuota`, `pago_cancelacion`, `cronograma`.
- **Dependencias:** Módulo 10 (Conciliación por Analista).

---

### Módulo 08: Mensajería de Soporte Cliente-Analista
- **Objetivo:** Ofrecer un canal de comunicación directo y seguro asociado a cada expediente de crédito.
- **Funcionalidad Principal:** Envío y visualización de mensajes e imágenes de soporte con control estricto IDOR.
- **Usuarios con Acceso:** Clientes y Analistas asignados.
- **Operaciones:** `EnviarMensaje`, endpoint `/imagenesChat/{archivo}`.
- **Pantallas:** Modal de chat en `Views/Login/MisSolicitudes.cshtml` e `HistorialEvaluaciones.cshtml`.
- **Controladores:** `LoginController.cs`, `Program.cs`.
- **Servicios:** N/A.
- **Tablas:** `mensaje`, `solicitud_credito`.
- **Dependencias:** Módulo 06, Módulo 09.

---

### Módulo 09: Mesa de Evaluación Crediticia (Analista)
- **Objetivo:** Proporcionar al analista las herramientas de análisis de riesgo, scoring y dictamen de solicitudes.
- **Funcionalidad Principal:** Cálculo de ratios de capacidad de pago (30%), ingresos netos, semáforo de riesgo, detección de inconsistencias declarativas, aprobación formal (con generación de cuotas), rechazo motivado o emisión de contrapropuestas.
- **Usuarios con Acceso:** Analistas de crédito.
- **Operaciones:** `ProgramaAnalista`, `SolicitudesPendientes`, `VerSolicitud`, `AprobarSolicitud`, `RechazarSolicitud`, `EnviarEvaluacion`, exportación PDF/Excel.
- **Pantallas:** `Views/Analista/ProgramaAnalista.cshtml`, `SolicitudesPendientes.cshtml`, `VerSolicitud.cshtml`.
- **Controladores:** `AnalistaController.cs`.
- **Servicios:** `ServicioEvaluacionCrediticia`, `EmailService`.
- **Tablas:** `solicitud_credito`, `perfil_financiero`, `cronograma`, `cuota`, `historial_estado`, `propuesta_credito`.
- **Dependencias:** Módulo 06, Módulo 07.

---

### Módulo 10: Conciliación y Validación de Pagos (Analista)
- **Objetivo:** Validar la legitimidad de las transferencias y váuchers de cuotas subidos por los clientes.
- **Funcionalidad Principal:** Aprobación de cuotas (`AprobarPagoCuota`) con paso a estado `"Pagado"` o rechazo con motivo (`RechazarPagoCuota`), con cierre automático de crédito al completar el 100% de la deuda.
- **Usuarios con Acceso:** Analistas de crédito.
- **Operaciones:** `GestionDePago`, `AprobarPagoCuota`, `RechazarPagoCuota`.
- **Pantallas:** `Views/Analista/GestionDePago.cshtml`.
- **Controladores:** `AnalistaController.cs`.
- **Servicios:** `EmailService`.
- **Tablas:** `pago_cuota`, `cuota`, `solicitud_credito`.
- **Dependencias:** Módulo 07.

---

### Módulo 11: Auditoría de Cancelaciones y Desistimientos (Analista)
- **Objetivo:** Tramitar formalmente las solicitudes de desistimiento emitidas por los solicitantes.
- **Funcionalidad Principal:** Aceptación o rechazo de cancelaciones voluntarias con registro histórico y preservación de datos financieros.
- **Usuarios con Acceso:** Analistas de crédito.
- **Operaciones:** `HistorialEvaluaciones`, `ProcesarDecisionCancelacion`.
- **Pantallas:** `Views/Analista/HistorialEvaluaciones.cshtml`.
- **Controladores:** `AnalistaController.cs`.
- **Servicios:** N/A.
- **Tablas:** `cancelacion_evaluacion`, `historial_estado`, `solicitud_credito`.
- **Dependencias:** Módulo 06.

---

### Módulo 12: Monitoreo, Alertas y Agenda Operativa (Analista)
- **Objetivo:** Brindar seguimiento a compromisos de pago, expedientes en observación y clientes morosos.
- **Funcionalidad Principal:** Calendario interactivo de vencimientos, gestión de alertas operativas y consulta de políticas de riesgo.
- **Usuarios con Acceso:** Analistas de crédito.
- **Operaciones:** `CalendarioRevisiones`, `AlertasNotificaciones`, `PoliticasRiesgo`, `CalificacionesServicio`.
- **Pantallas:** `Views/Analista/CalendarioRevisiones.cshtml`, `AlertasNotificaciones.cshtml`, `PoliticasRiesgo.cshtml`.
- **Controladores:** `AnalistaController.cs`.
- **Servicios:** N/A.
- **Tablas:** `solicitud_credito`, `cuota`, `comentario_cliente`.
- **Dependencias:** Módulo 09.

---

### Módulo 13: Dashboard Ejecutivo y Control Estratégico (Administrador)
- **Objetivo:** Supervisión consolidada de la cartera crediticia de la institución financiera.
- **Funcionalidad Principal:** Métricas en tiempo real de colocación total, cobranzas acumuladas, saldo por cobrar, morosidad y colocación por analista.
- **Usuarios con Acceso:** Administradores.
- **Operaciones:** `ProgramaAdministrador`.
- **Pantallas:** `Views/Administrador/ProgramaAdministrador.cshtml`.
- **Controladores:** `AdministradorController.cs`.
- **Servicios:** N/A.
- **Tablas:** `solicitud_credito`, `pago_cuota`, `cuota`, `usuario`.
- **Dependencias:** Módulo 09, Módulo 10.

---

### Módulo 14: Gestión de Analistas y Reasignación de Cartera (Administrador)
- **Objetivo:** Control del personal de créditos y distribución equitativa de expedientes.
- **Funcionalidad Principal:** Creación de usuarios analistas, activación/desactivación y transferencia en bloque de solicitudes entre analistas.
- **Usuarios con Acceso:** Administradores.
- **Operaciones:** `Analistas`, `CrearReemplazarAnalista`, `ReemplazarAnalistaExistente`.
- **Pantallas:** `Views/Administrador/Analistas.cshtml`.
- **Controladores:** `AdministradorController.cs`.
- **Servicios:** N/A.
- **Tablas:** `usuario`, `solicitud_credito`.
- **Dependencias:** Módulo 09.

---

### Módulo 15: Supervisión Global de Clientes y Créditos (Administrador)
- **Objetivo:** Supervisión de la base de usuarios y fiscalización de solicitudes otorgadas.
- **Funcionalidad Principal:** Búsqueda paginada de clientes, edición administrativa, bloqueo de cuentas y consulta de cronogramas globales.
- **Usuarios con Acceso:** Administradores.
- **Operaciones:** `Clientes`, `EditarClienteAdmin`, `EliminarClienteAdmin`, `Creditos`, `CronogramaAdmin`.
- **Pantallas:** `Views/Administrador/Clientes.cshtml`, `Creditos.cshtml`.
- **Controladores:** `AdministradorController.cs`.
- **Servicios:** N/A.
- **Tablas:** `usuario`, `solicitud_credito`, `cronograma`, `cuota`.
- **Dependencias:** Módulo 06.

---

### Módulo 16: Monitoreo Global de Pagos y Conciliación Contable (Administrador)
- **Objetivo:** Auditoría financiera de la recaudación y liquidaciones en la plataforma.
- **Funcionalidad Principal:** Monitoreo transversal de pagos, filtros por entidad bancaria y exportación a planillas contables.
- **Usuarios con Acceso:** Administradores.
- **Operaciones:** `Pagos`, `PagosExcel`, `PagosPdf`.
- **Pantallas:** `Views/Administrador/Pagos.cshtml`.
- **Controladores:** `AdministradorController.cs`.
- **Servicios:** N/A.
- **Tablas:** `pago_cuota`, `pago_cancelacion`, `cuota`.
- **Dependencias:** Módulo 07, Módulo 10.

---

### Módulo 17: Motor de Reportería y Exportaciones Institucionales (Administrador)
- **Objetivo:** Generación y custodia de archivos analíticos en formatos PDF y Excel.
- **Funcionalidad Principal:** Generación en segundo plano de reportes de cartera y repositorio de descargas en la nube.
- **Usuarios con Acceso:** Administradores.
- **Operaciones:** `GenerarReportes`, `GenerarReporte`, `Exportaciones`, `DescargarExportacion`, `EliminarExportacion`.
- **Pantallas:** `Views/Administrador/GenerarReportes.cshtml`, `Exportaciones.cshtml`.
- **Controladores:** `AdministradorController.cs`.
- **Servicios:** `QuestPDF`, `ClosedXML`.
- **Tablas:** `reporte_generado`.
- **Dependencias:** Módulo 13, Módulo 15.

---

### Módulo 18: Centro de Notificaciones Masivas y Plantillas (Administrador)
- **Objetivo:** Envío de comunicaciones oficiales y campañas de cobranza a clientes o analistas.
- **Funcionalidad Principal:** Selección de plantillas institucionales preconfiguradas y despacho masivo por correo electrónico.
- **Usuarios con Acceso:** Administradores.
- **Operaciones:** `CentroNotificaciones`, `EnviarNotificacionAdmin`.
- **Pantallas:** `Views/Administrador/CentroNotificaciones.cshtml`.
- **Controladores:** `AdministradorController.cs`.
- **Servicios:** `EmailService`.
- **Tablas:** `plantilla_notificacion`, `notificacion_admin`.
- **Dependencias:** Módulo 01, Módulo 14.

---

### Módulo 19: Mesa de Ayuda y Soporte Interno vía WebSocket SignalR
- **Objetivo:** Comunicación en tiempo real entre analistas y administradores para soporte y resolución de incidencias.
- **Funcionalidad Principal:** Hub SignalR (`ChatAnalistaHub`) con persistencia de mensajes y confirmación de tickets de soporte.
- **Usuarios con Acceso:** Analistas y Administradores.
- **Operaciones:** Conexión a `/chatAnalistaHub`, `ContactarSoporte`, `ConfirmarSolicitudSoporte`.
- **Pantallas:** `Views/Analista/ContactarSoporte.cshtml`.
- **Controladores:** `AnalistaController.cs`, `AdministradorController.cs`, `ChatAnalistaHub.cs`.
- **Servicios:** ASP.NET Core SignalR.
- **Tablas:** `mensaje_admin_analista`, `solicitud_soporte`.
- **Dependencias:** Módulo 09, Módulo 13.

---

### Módulo 20: Autenticador Móvil y TOTP (CrediPlus Authenticator APK)
- **Objetivo:** Permitir la vinculación de un segundo factor en dispositivos móviles Android.
- **Funcionalidad Principal:** Generación de claves TOTP, vinculación con app móvil y distribución del archivo APK.
- **Usuarios con Acceso:** Clientes.
- **Operaciones:** `VincularDispositivoAuthenticator`, `PrepararConfiguracionTotp`, `ConfirmarConfiguracionTotp`, `DescargarAuthenticator`.
- **Pantallas:** `Views/Login/Configuracion.cshtml`.
- **Controladores:** `LoginController.cs`.
- **Servicios:** N/A.
- **Tablas:** `autenticador_dispositivo`, `autenticador_solicitud`.
- **Dependencias:** Módulo 03.
