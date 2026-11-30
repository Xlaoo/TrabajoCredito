# DOCUMENTO 05: MATRIZ DE TRAZABILIDAD DE REQUISITOS (RTM)
## SISTEMA DE GESTIÓN CREDITICIA Y EVALUACIÓN BIOMÉTRICA CREDIPLUS

---

## 1. INTRODUCCIÓN

La Matriz de Trazabilidad de Requisitos (RTM) vincula cada elemento de la ingeniería de software de **CrediPlus** desde las necesidades del usuario (Historias de Usuario) hasta su materialización técnica en el código fuente (Requisitos Funcionales, Requisitos No Funcionales, Pantallas, Controladores, Servicios y Entidades de Base de Datos). Esta matriz demuestra que cada funcionalidad documentada cuenta con respaldo concreto en la implementación real.

---

## 2. MATRIZ DE TRAZABILIDAD INTEGRAL

| Módulo | Historia de Usuario | Requisito Funcional | Requisito No Funcional | Pantalla / Vista | Controlador | Servicio Involucrado | Entidad / Tabla BD | Evidencia en Código |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **M01: Onboarding y Registro** | HU-001 | RF-001 | RNF-003, RNF-004, RNF-005, RNF-006 | `Login/Registro.cshtml` | `LoginController.cs` | `UsuariService`, `EmailService`, `PasswordPolicyHelper` | `usuario` | `LoginController.cs:308-395` |
| **M02: Seguridad Biométrica** | HU-002 | RF-002 | RNF-012, RNF-017 | `Login/IniciarSesion.cshtml` | `LoginController.cs` | `ServicioEmbeddingVoz` | `usuario.EmbeddingVoz` | `LoginController.cs:907-1050` |
| **M03: Autenticación Primaria** | HU-003 | RF-003 | RNF-001, RNF-005, RNF-006 | `Login/IniciarSesion.cshtml` | `LoginController.cs` | `RecaptchaService` | `usuario` | `LoginController.cs:620-750` |
| **M03: Autenticación Primaria** | HU-003 | RF-004 | RNF-006, RNF-007, RNF-023 | `Login/IniciarSesion.cshtml` | `LoginController.cs` | `RecaptchaService` | N/A (Google API) | `RecaptchaService.cs:52-160` |
| **M03: Autenticación Primaria** | HU-003 | RF-005 | RNF-001, RNF-005 | `Login/IniciarSesion.cshtml` | `LoginController.cs` | N/A (Sesión / Cache) | N/A | `LoginController.cs:625-637` |
| **M02: Seguridad Biométrica** | HU-004 | RF-006 | RNF-001, RNF-012, RNF-017 | `Login/IniciarSesion.cshtml` | `LoginController.cs` | `ServicioEmbeddingVoz` | `usuario` | `LoginController.cs:1576-1850` |
| **M03: Autenticación Primaria** | HU-005 | RF-007 | RNF-001, RNF-005 | `Login/IniciarSesion.cshtml` | `LoginController.cs` | `EmailService` | `usuario` | `LoginController.cs:3124-3250` |
| **M02: Seguridad Biométrica** | HU-006 | RF-008 | RNF-001, RNF-012 | `Login/IniciarSesion.cshtml` | `LoginController.cs` | `ServicioEmbeddingVoz`, `EmailService` | `usuario` | `LoginController.cs:3395-3700` |
| **M04: Recuperación de Clave** | HU-006 | RF-009, RF-010 | RNF-003, RNF-004, RNF-006 | `Login/OlvideContrasena.cshtml` | `LoginController.cs` | `EmailService`, `RecaptchaService`, `PasswordPolicyHelper` | `usuario` | `LoginController.cs:2031-2800` |
| **M05: Motor Financiero** | HU-007 | RF-010 | RNF-013, RNF-016 | `Login/SimuladorCredito.cshtml` | `LoginController.cs` | `ServicioEvaluacionCrediticia` | N/A | `LoginController.cs:4931`, `simulador-credito.js` |
| **M06: Solicitudes de Crédito** | HU-008 | RF-011 | RNF-008, RNF-013 | `Login/SolicitarCredito.cshtml` | `LoginController.cs` | N/A | `solicitud_credito`, `historial_estado` | `LoginController.cs:4044-4240` |
| **M06: Solicitudes de Crédito** | HU-009 | RF-014 | RNF-008, RNF-010 | `Login/MisSolicitudes.cshtml` | `LoginController.cs` | N/A | `solicitud_credito`, `cronograma`, `cuota` | `LoginController.cs:4244-4300` |
| **M06: Solicitudes de Crédito** | HU-010 | RF-012 | RNF-008 | `Login/MisSolicitudes.cshtml` | `LoginController.cs` | N/A | `solicitud_credito` | `LoginController.cs:5169-5240` |
| **M06: Solicitudes de Crédito** | HU-010 | RF-013 | RNF-008, RNF-018 | `Login/MisSolicitudes.cshtml` | `LoginController.cs` | N/A | `solicitud_credito`, `cancelacion_evaluacion`, `historial_estado` | `LoginController.cs:5514-5620` |
| **M07: Cobranzas y Pagos** | HU-011 | RF-015 | RNF-008, RNF-013 | `Login/PagosPendientes.cshtml` | `LoginController.cs` | N/A | `cuota`, `pago_cuota` | `LoginController.cs:5250-5340` |
| **M07: Cobranzas y Pagos** | HU-012 | RF-016 | RNF-008, RNF-009 | `Login/PagosPendientes.cshtml` | `LoginController.cs` | N/A | `pago_cancelacion`, `cuota`, `solicitud_credito` | `LoginController.cs:4939-5100` |
| **M08: Mensajería de Soporte** | HU-013 | RF-017 | RNF-005, RNF-008 | Modal en `MisSolicitudes.cshtml` | `LoginController.cs` | N/A | `mensaje`, `solicitud_credito` | `LoginController.cs:7590-7750`, `Program.cs:535` |
| **M09: Experiencia del Cliente** | HU-018 | RF-018 | RNF-013 | `Login/DashboardCliente.cshtml` | `LoginController.cs` | N/A | `comentario_cliente` | `LoginController.cs:5719-5750` |
| **M10: Autenticador Móvil** | HU-020 | RF-019 | RNF-001, RNF-016 | `Login/Configuracion.cshtml` | `LoginController.cs` | N/A | `autenticador_dispositivo`, `autenticador_solicitud` | `LoginController.cs:5905-6600` |
| **M11: Mesa de Evaluación** | HU-015 | RF-026 | RNF-002, RNF-010 | `Analista/ProgramaAnalista.cshtml` | `AnalistaController.cs` | N/A | `solicitud_credito`, `cuota` | `AnalistaController.cs:36-100` |
| **M11: Mesa de Evaluación** | HU-016 | RF-027 | RNF-002, RNF-010 | `Analista/SolicitudesPendientes.cshtml` | `AnalistaController.cs` | N/A | `solicitud_credito`, `usuario` | `AnalistaController.cs:107-130` |
| **M11: Mesa de Evaluación** | HU-017 | RF-020, RF-021 | RNF-002, RNF-015 | `Analista/VerSolicitud.cshtml` | `AnalistaController.cs` | `ServicioEvaluacionCrediticia` | `perfil_financiero`, `historial_crediticio`, `resumen_crediticio` | `AnalistaController.cs:133-210`, `ServicioEvaluacionCrediticia.cs` |
| **M11: Mesa de Evaluación** | HU-018 | RF-022 | RNF-002, RNF-018 | `Analista/VerSolicitud.cshtml` | `AnalistaController.cs` | `EmailService` | `solicitud_credito`, `cronograma`, `cuota`, `historial_estado` | `AnalistaController.cs:787-950` |
| **M11: Mesa de Evaluación** | HU-019 | RF-023 | RNF-002 | `Analista/VerSolicitud.cshtml` | `AnalistaController.cs` | `EmailService` | `solicitud_credito`, `historial_estado` | `AnalistaController.cs:654-720` |
| **M11: Mesa de Evaluación** | HU-020 | RF-024 | RNF-002 | `Analista/VerSolicitud.cshtml` | `AnalistaController.cs` | `EmailService` | `propuesta_credito`, `solicitud_credito` | `AnalistaController.cs:1189-1250` |
| **M12: Cobranzas y Pagos (Analista)** | HU-021 | RF-025 | RNF-002, RNF-008 | `Analista/GestionDePago.cshtml` | `AnalistaController.cs` | `EmailService` | `pago_cuota`, `cuota`, `solicitud_credito` | `AnalistaController.cs:2697-2760` |
| **M13: Cancelaciones (Analista)** | HU-022 | RF-026 | RNF-002 | `Analista/HistorialEvaluaciones.cshtml` | `AnalistaController.cs` | `EmailService` | `cancelacion_evaluacion`, `historial_estado` | `AnalistaController.cs:1756-1850` |
| **M11: Mesa de Evaluación** | HU-023 | RF-035 | RNF-002, RNF-010 | `Analista/VerSolicitud.cshtml` | `AnalistaController.cs` | N/A (iText / OpenXML) | `cronograma`, `cuota` | `AnalistaController.cs:1489-1650` |
| **M14: Agenda del Analista** | HU-030 | RF-027 | RNF-002 | `Analista/CalendarioRevisiones.cshtml` | `AnalistaController.cs` | N/A | `solicitud_credito`, `cuota` | `AnalistaController.cs:2097-2150` |
| **M15: Soporte Analista-Admin** | HU-024 | RF-034 | RNF-002, RNF-016 | `Analista/ContactarSoporte.cshtml` | `AnalistaController.cs`, `ChatAnalistaHub.cs` | N/A (SignalR Hub) | `mensaje_admin_analista`, `solicitud_soporte` | `AnalistaController.cs:2775-2850`, `ChatAnalistaHub.cs` |
| **M16: Dashboard Ejecutivo** | HU-025 | RF-028 | RNF-002, RNF-010 | `Administrador/ProgramaAdministrador.cshtml` | `AdministradorController.cs` | N/A | `solicitud_credito`, `pago_cuota`, `cuota`, `usuario` | `AdministradorController.cs:277-450` |
| **M17: Gestión de Analistas** | HU-026 | RF-029 | RNF-002, RNF-018 | `Administrador/Analistas.cshtml` | `AdministradorController.cs` | N/A | `usuario`, `solicitud_credito` | `AdministradorController.cs:32-250` |
| **M18: Gestión de Clientes** | HU-027 | RF-030 | RNF-002, RNF-011 | `Administrador/Clientes.cshtml` | `AdministradorController.cs` | N/A | `usuario`, `actividad_administrador` | `AdministradorController.cs:3910-4150` |
| **M19: Supervisión de Créditos** | HU-028 | RF-041 | RNF-002, RNF-011 | `Administrador/Creditos.cshtml` | `AdministradorController.cs` | N/A | `solicitud_credito`, `cronograma`, `cuota` | `AdministradorController.cs:4200-4500` |
| **M20: Monitoreo de Pagos** | HU-029 | RF-031 | RNF-002, RNF-011 | `Administrador/Pagos.cshtml` | `AdministradorController.cs` | N/A | `pago_cuota`, `pago_cancelacion`, `cuota` | `AdministradorController.cs:3191-3750` |
| **M21: Reportería Avanzada** | HU-030 | RF-032 | RNF-002, RNF-010 | `Administrador/GenerarReportes.cshtml`, `Exportaciones.cshtml` | `AdministradorController.cs` | N/A | `reporte_generado` | `AdministradorController.cs:779-1050` |
| **M22: Notificaciones Masivas** | HU-031 | RF-033 | RNF-002 | `Administrador/CentroNotificaciones.cshtml` | `AdministradorController.cs` | `EmailService` | `plantilla_notificacion`, `notificacion_admin` | `AdministradorController.cs:1172-1280` |
| **M15: Soporte Analista-Admin** | HU-032 | RF-034 | RNF-002, RNF-016 | `Administrador/ProgramaAdministrador.cshtml` | `AdministradorController.cs`, `ChatAnalistaHub.cs` | N/A (SignalR Hub) | `mensaje_admin_analista`, `solicitud_soporte` | `AdministradorController.cs:136-160`, `ChatAnalistaHub.cs` |
| **M03: Control de Acceso** | HU-003 | RF-035 | RNF-001 | Todas las vistas | `LoginController.cs` | N/A | N/A (Sesión / Cookies) | `LoginController.cs`, `Program.cs:328` |

---

## 3. RESUMEN DE COBERTURA

- **Total de Historias de Usuario Trazadas:** 32
- **Total de Requisitos Funcionales Trazados:** 35
- **Total de Requisitos No Funcionales Mapeados:** 24
- **Total de Entidades de Base de Datos Vinculadas:** 24 tablas en `UsuarioContext`
- **Total de Vistas Trazadas:** 35 vistas Razor
- **Porcentaje de Trazabilidad con Evidencia en Código:** 100%
