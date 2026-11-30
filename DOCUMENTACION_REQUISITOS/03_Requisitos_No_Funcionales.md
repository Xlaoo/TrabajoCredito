# DOCUMENTO 03: ESPECIFICACIÓN DE REQUISITOS NO FUNCIONALES (RNF)
## SISTEMA DE GESTIÓN CREDITICIA Y EVALUACIÓN BIOMÉTRICA CREDIPLUS

---

## 1. INTRODUCCIÓN

Este documento define los Requisitos No Funcionales (RNF) de **CrediPlus**, agrupados formalmente en siete categorías: Seguridad, Rendimiento, Usabilidad, Compatibilidad, Disponibilidad y Confiabilidad, Mantenibilidad, y Portabilidad y Despliegue. Cada requisito contiene su justificación técnica, criterios de verificación verificables en el código fuente, la evidencia real hallada y su estado de cumplimiento comprobado.

---

## 2. CATEGORÍA A: SEGURIDAD

### RNF-001: Autenticación Basada en Cookies con Protección Estricta y Validación de Principal
- **Código:** RNF-001
- **Categoría:** Seguridad - Autenticación y Manejo de Sesión
- **Nombre:** Cookie Authentication Segura con `OnValidatePrincipal`
- **Descripción:** Las sesiones de usuario deben gestionarse exclusivamente mediante cookies de autenticación HTTP con atributos `HttpOnly = true`, `SameSite = Lax` y política `Secure` dinámica (obligatoria `Always` en producción mediante HTTPS y `SameAsRequest` en desarrollo local). Además, cada petición debe verificar en la base de datos que el usuario siga existiendo y mantenga `EstadoActivo = 1` mediante el evento `OnValidatePrincipal`.
- **Justificación:** Previene el secuestro de sesiones (Session Hijacking) mediante scripts maliciosos (XSS) y garantiza que un usuario suspendido o desactivado por un administrador sea expulsado inmediatamente de cualquier sesión activa.
- **Criterio de Verificación:** Inspección de `Program.cs` en la sección `AddAuthentication().AddCookie()`.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L296-L330).
- **Estado:** Implementado.

---

### RNF-002: Control de Acceso Basado en Roles (RBAC) Estricto
- **Código:** RNF-002
- **Categoría:** Seguridad - Autorización
- **Nombre:** Control de Acceso por Roles (RBAC) con Atributos `[Authorize(Roles = "...")]`
- **Descripción:** Cada controlador y método de acción debe restringir el acceso según el rol del usuario autenticado (`Cliente`, `Analista`, `Administrador`). Intentos de acceso a recursos de mayor privilegio deben retornar `403 Forbid` o redirigir a `/Login/AccesoDenegado`.
- **Justificación:** Impide la elevación de privilegios horizontal o vertical y asegura que clientes no puedan acceder a paneles administrativos o viceversa.
- **Criterio de Verificación:** Revisión de atributos `[Authorize(Roles = "...")]` en `AdministradorController`, `AnalistaController` y rutas de clientes en `LoginController`.
- **Evidencia Encontrada:** `AdministradorController` decorado con `[Authorize(Roles = "Administrador")]`, `AnalistaController` con `[Authorize(Roles = "Analista")]`, `ChatAnalistaHub` con `[Authorize(Roles = "Analista,Administrador")]`.
- **Estado:** Implementado.

---

### RNF-003: Almacenamiento Criptográfico Seguro de Contraseñas
- **Código:** RNF-003
- **Categoría:** Seguridad - Protección de Contraseñas
- **Nombre:** Hashing seguro y verificación de contraseñas con sal (Salt)
- **Descripción:** Las contraseñas de todos los usuarios deben procesarse mediante algoritmos de derivación de claves criptográficas robustos con sal única. En ningún caso las contraseñas se almacenan o registran en texto plano en la base de datos ni en logs.
- **Justificación:** Cumplimiento de estándares OWASP y protección contra ataques de volcado de base de datos (Database Dump) y tablas arcoíris.
- **Criterio de Verificación:** Métodos de registro y cambio de clave en `LoginController` y clase auxiliar `PasswordPolicyHelper`.
- **Evidencia Encontrada:** [PasswordPolicyHelper.cs](file:///d:/TrabajoCredito/trabajo/Service/PasswordPolicyHelper.cs), [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L350-L380).
- **Estado:** Implementado.

---

### RNF-004: Política de Complejidad de Contraseñas Institucional
- **Código:** RNF-004
- **Categoría:** Seguridad - Protección de Contraseñas
- **Nombre:** Validación de robustez de contraseñas
- **Descripción:** Las contraseñas deben cumplir obligatoriamente: longitud mínima de 8 caracteres, al menos una letra mayúscula, una letra minúscula, un dígito numérico y un carácter especial (`!@#$%^&*...`).
- **Justificación:** Reduce el riesgo de ataques por diccionario y fuerza bruta en línea.
- **Criterio de Verificación:** Función `PasswordPolicyHelper.ValidarContrasena` ejecutada antes de registrar o cambiar contraseña.
- **Evidencia Encontrada:** [PasswordPolicyHelper.cs](file:///d:/TrabajoCredito/trabajo/Service/PasswordPolicyHelper.cs#L10-L60).
- **Estado:** Implementado.

---

### RNF-005: Protección Antifalsificación de Peticiones en Sitios Cruzados (CSRF)
- **Código:** RNF-005
- **Categoría:** Seguridad - Protección frente a Ataques
- **Nombre:** Tokens Antifalsificación sincronizados en cabecera HTTP
- **Descripción:** El sistema debe configurar protección antifalsificación global en `Program.cs` (`AddAntiforgery`) estableciendo el nombre de cabecera `RequestVerificationToken`. Todos los endpoints POST AJAX y formularios Razor deben enviar y validar dicho token.
- **Justificación:** Neutraliza vulnerabilidades CSRF donde un atacante engaña al navegador para ejecutar acciones no deseadas en nombre del usuario autenticado.
- **Criterio de Verificación:** Configuración en `Program.cs` y presencia de `RequestVerificationToken` en cabeceras Fetch de JavaScript.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L241-L249), vistas Razor con `@Html.AntiForgeryToken()`, JS con `headers: { 'RequestVerificationToken': ... }`.
- **Estado:** Implementado.

---

### RNF-006: Mitigación de Bots y Fuerza Bruta con Google reCAPTCHA v3
- **Código:** RNF-006
- **Categoría:** Seguridad - Protección CAPTCHA y Anti-Bot
- **Nombre:** Verificación analítica de tráfico basada en puntuación
- **Descripción:** Los formularios públicos de Registro, Inicio de Sesión y Recuperación de Contraseña deben generar y validar en el backend tokens criptográficos de Google reCAPTCHA v3 con comprobación de umbral de puntuación (`score >= 0.5`) y acción contextual (`iniciar_sesion`, `registro`, `recuperar_clave`).
- **Justificación:** Protege contra credenciales robadas (Credential Stuffing), ataques automatizados de denegación de servicio y creación masiva de cuentas falsas sin degradar la experiencia de usuario con retos visuales.
- **Criterio de Verificación:** Implementación de `IRecaptchaService` y pruebas unitarias de 15 escenarios en `RecaptchaServiceTests`.
- **Evidencia Encontrada:** [RecaptchaService.cs](file:///d:/TrabajoCredito/trabajo/Service/RecaptchaService.cs), [RecaptchaServiceTests.cs](file:///d:/TrabajoCredito/TestTrabajoCredito/RecaptchaServiceTests.cs).
- **Estado:** Implementado.

---

### RNF-007: Cabeceras de Seguridad HTTP y Content Security Policy (CSP) Estricta
- **Código:** RNF-007
- **Categoría:** Seguridad - Endurecimiento de Navegador (Hardening)
- **Nombre:** Emisión de cabeceras OWASP y Content-Security-Policy restrictiva
- **Descripción:** El servidor debe emitir en cada respuesta HTTP las siguientes cabeceras de seguridad:
  - `X-Content-Type-Options: nosniff`
  - `X-Frame-Options: DENY`
  - `Referrer-Policy: strict-origin-when-cross-origin`
  - `Permissions-Policy: microphone=(self), camera=(), geolocation=(), payment=(), usb=(), display-capture=()`
  - `Cross-Origin-Opener-Policy: same-origin-allow-popups`
  - `X-Permitted-Cross-Domain-Policies: none`
  - `Content-Security-Policy` restrictiva sin comodines en `connect-src` ni `script-src`, limitando los orígenes externos a `cdn.jsdelivr.net`, `cdnjs.cloudflare.com`, `google.com/recaptcha`, `gstatic.com`.
  - `Strict-Transport-Security: max-age=31536000; includeSubDomains` en conexiones HTTPS y proxies Northflank.
- **Justificación:** Previene ataques XSS, Clickjacking, MIME Confusion e inyección de recursos externos no autorizados.
- **Criterio de Verificación:** Middleware de seguridad en `Program.cs` y 19 pruebas de integración en `SecurityHeadersTests.cs`.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L430-L496), [SecurityHeadersTests.cs](file:///d:/TrabajoCredito/TestTrabajoCredito/SecurityHeadersTests.cs).
- **Estado:** Implementado.

---

### RNF-008: Protección contra Acceso Inseguro a Objetos Directos (Anti-IDOR)
- **Código:** RNF-008
- **Categoría:** Seguridad - Autorización de Datos
- **Nombre:** Verificación estricta de propiedad sobre recursos de clientes y archivos de chat
- **Descripción:** Toda consulta o mutación de solicitudes de crédito, cronogramas, pagos e imágenes de chat debe comprobar en el backend que el recurso pertenezca al usuario en sesión (`SOLICITUD_CREDITO.Usuario_Id_Usuario == usuario.Id`) o que el solicitante sea un Analista o Administrador autorizado.
- **Justificación:** Evita que clientes maliciosos accedan o modifiquen información financiera, imágenes privadas o solicitudes de otros clientes alterando parámetros en la URL o cuerpo de petición.
- **Criterio de Verificación:** Endpoint seguro `/imagenesChat/{archivo}` en `Program.cs` y cláusulas `.Where(s => s.Usuario_Id_Usuario == usuario.Id)` en `LoginController`.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L535-L587), [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L4250-L4280).
- **Estado:** Implementado.

---

### RNF-009: Control Anti-Tampering en Liquidaciones Monetarias
- **Código:** RNF-009
- **Categoría:** Seguridad - Integridad de Transacciones
- **Nombre:** Validación del lado del servidor de saldos de liquidación
- **Descripción:** El sistema debe recalcular en el backend el saldo exacto de liquidación de un crédito sumando las cuotas pendientes antes de aceptar un pago por cancelación total. Si el monto enviado por el cliente difiere del cálculo del servidor, la transacción se aborta inmediatamente.
- **Justificación:** Neutraliza ataques de manipulación en el cliente (Client-Side Tampering / F12) donde el usuario altera el monto en el DOM o mediante herramientas como Postman.
- **Criterio de Verificación:** Implementación de validación en `LoginController.RegistrarCancelacion` y pruebas en `CreditosTests.cs`.
- **Evidencia Encontrada:** [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L4960-L5020).
- **Estado:** Implementado.

---

## 3. CATEGORÍA B: RENDIMIENTO

### RNF-010: Consultas Asíncronas y AsNoTracking para Consultas de Lectura
- **Código:** RNF-010
- **Categoría:** Rendimiento - Base de Datos
- **Nombre:** Optimización de consultas Entity Framework Core con `.AsNoTracking()`
- **Descripción:** Las consultas de solo lectura en `UsuarioContext` que no requieren mutación de estado deben invocar `.AsNoTracking()` y métodos asíncronos (`ToListAsync`, `FirstOrDefaultAsync`) para liberar hilos del ThreadPool y minimizar el consumo de memoria en el rastreador de cambios (Change Tracker).
- **Justificación:** Aumenta el rendimiento y la concurrencia del servidor bajo cargas elevadas.
- **Criterio de Verificación:** Búsqueda en los controladores de patrones `AsNoTracking().ToListAsync()`.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L322), [LoginController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/LoginController.cs#L1665), [AnalistaController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AnalistaController.cs).
- **Estado:** Implementado.

---

### RNF-011: Paginación del Lado del Servidor en Módulos Administrativos
- **Código:** RNF-011
- **Categoría:** Rendimiento - Carga de Información
- **Nombre:** Paginación de registros mediante `.Skip()` y `.Take()`
- **Descripción:** Los listados de clientes, solicitudes de crédito y pagos en `AdministradorController` deben implementarse con paginación en base de datos dividiendo los resultados en bloques de 10 a 20 registros por página.
- **Justificación:** Evita la sobrecarga de memoria del servidor y del navegador al no transferir miles de registros simultáneamente.
- **Criterio de Verificación:** Métodos `Clientes` y `Creditos` en `AdministradorController`.
- **Evidencia Encontrada:** [AdministradorController.cs](file:///d:/TrabajoCredito/trabajo/Controllers/AdministradorController.cs#L3910-L4250).
- **Estado:** Implementado.

---

### RNF-012: Tiempo de Respuesta de Inferencia de Biometría de Voz
- **Código:** RNF-012
- **Categoría:** Rendimiento - Procesamiento
- **Nombre:** Optimización de extracción de embeddings mediante modelo ONNX compilado
- **Descripción:** La extracción del vector de 192 floats debe ejecutarse en memoria a través de una única instancia singleton de `InferenceSession` cargada al arrancar la aplicación (`ServicioEmbeddingVoz`), compartiendo la conversión de audio FFmpeg para evitar duplicación de I/O de disco.
- **Justificación:** Garantiza que la inferencia de red neuronal para autenticación vocal se complete en un tiempo adecuado sin recrear sesiones de ejecución ONNX por cada petición.
- **Criterio de Verificación:** Inyección como Singleton en `Program.cs` y ejecución en `ServicioEmbeddingVoz.cs`.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L288), [ServicioEmbeddingVoz.cs](file:///d:/TrabajoCredito/trabajo/Service/ServicioEmbeddingVoz.cs#L30-L40).
- **Estado:** Implementado.
- **Nota Técnica:** *No se declaran métricas en milisegundos no medidas en pruebas de carga reales.*

---

## 4. CATEGORÍA C: USABILIDAD Y EXPERIENCIA DE USUARIO

### RNF-013: Diseño Adaptativo (Responsive Design) con Bootstrap 5
- **Código:** RNF-013
- **Categoría:** Usabilidad - Diseño de Interfaces
- **Nombre:** Interfaz adaptable a pantallas de escritorio, tabletas y móviles
- **Descripción:** Todas las vistas de la aplicación deben utilizar el sistema de rejilla flexible (Grid System), contenedores fluidos y componentes responsivos de Bootstrap 5.3, permitiendo una experiencia coherente tanto en ordenadores de sobremesa como en navegadores móviles.
- **Justificación:** Asegura la accesibilidad del portal de clientes desde smartphones para solicitar préstamos y cargar váuchers de pago.
- **Criterio de Verificación:** Uso de clases `col-12 col-md-6 col-lg-4`, `d-flex`, `table-responsive` en `Views/`.
- **Evidencia Encontrada:** Vistas Razor en `trabajo/Views/Login/`, `trabajo/Views/Shared/_LayoutCliente.cshtml`.
- **Estado:** Implementado.

---

### RNF-014: Retroalimentación Visual Inmediata y Manejo de Estados de Carga
- **Código:** RNF-014
- **Categoría:** Usabilidad - Navegación y Estados
- **Nombre:** Spinners de carga y deshabilitación preventiva de botones
- **Descripción:** Al enviar formularios críticos (inicio de sesión, registro, carga de pagos, solicitud de crédito), los botones deben deshabilitarse automáticamente y mostrar un indicador de carga (`spinner-border-sm`) mientras se procesa la solicitud asíncrona.
- **Justificación:** Evita el doble envío involuntario de formularios (Double Submit) y brinda retroalimentación clara al usuario sobre el procesamiento en curso.
- **Criterio de Verificación:** Inspección de funciones de envío en `iniciar-sesion.js`, `registro.js`, `olvide-contrasena.js`.
- **Evidencia Encontrada:** [iniciar-sesion.js](file:///d:/TrabajoCredito/trabajo/wwwroot/js/iniciar-sesion.js#L2024-L2028), [registro.js](file:///d:/TrabajoCredito/trabajo/wwwroot/js/registro.js#L613-L616).
- **Estado:** Implementado.

---

### RNF-015: Mensajes de Error Descriptivos y Amigables al Usuario
- **Código:** RNF-015
- **Categoría:** Usabilidad - Mensajes de Error
- **Nombre:** Claridad en las alertas sin revelar información interna del sistema
- **Descripción:** Las excepciones y validaciones deben presentarse en contenedores de alerta destacados (`alert alert-danger`, `alert alert-warning`), explicando en lenguaje claro la causa del rechazo (ej. "DNI o contraseña incorrectos", "El comprobante ya fue registrado") sin exponer trazas de error (Stack Traces) de base de datos ni datos de infraestructura.
- **Justificación:** Previene fuga de información técnica sensible (Information Disclosure) y mejora la comprensión del usuario.
- **Criterio de Verificación:** Respuestas JSON sanitizadas en controladores `LoginController`, `AnalistaController`.
- **Evidencia Encontrada:** Respuestas `{ ok = false, mensaje = "..." }` en todos los controladores.
- **Estado:** Implementado.

---

## 5. CATEGORÍA D: COMPATIBILIDAD

### RNF-016: Compatibilidad con Motores de Navegadores Web Modernos
- **Código:** RNF-016
- **Categoría:** Compatibilidad - Navegadores
- **Nombre:** Compatibilidad multiplataforma en navegadores basados en Chromium, Gecko y WebKit
- **Descripción:** La aplicación debe funcionar sin errores de renderizado ni de ejecución de scripts en las versiones modernas de Google Chrome, Mozilla Firefox, Microsoft Edge y Apple Safari.
- **Justificación:** Garantiza la universalidad del acceso de los clientes y analistas financieros.
- **Criterio de Verificación:** Uso de estándares HTML5, CSS3, ECMAScript 2020+ (Fetch API, Promises, async/await) y Web Audio API.
- **Evidencia Encontrada:** Código JavaScript nativo modular sin dependencias de plugins propietarios obsoletos.
- **Estado:** Implementado.

---

### RNF-017: Compatibilidad de Formato de Audio para Biometría Vocal
- **Código:** RNF-017
- **Categoría:** Compatibilidad - Dispositivos y Audio
- **Nombre:** Normalización de códecs de audio del cliente (WebM/Opus a WAV PCM)
- **Descripción:** Dado que Chrome y Firefox graban por defecto en contenedor WebM con códec Opus mediante `MediaRecorder`, el backend debe incorporar FFmpeg (`Xabe.FFmpeg`) para convertir automáticamente el audio recibido a WAV PCM mono 16 kHz antes de alimentar el motor de embeddings ONNX.
- **Justificación:** Permite la captura de audio transparente desde cualquier navegador sin exigir configuraciones especiales de hardware al cliente.
- **Criterio de Verificación:** Método `ConvertirAudioAWavPcm16k` en `ServicioEmbeddingVoz.cs`.
- **Evidencia Encontrada:** [ServicioEmbeddingVoz.cs](file:///d:/TrabajoCredito/trabajo/Service/ServicioEmbeddingVoz.cs#L43-L75).
- **Estado:** Implementado.

---

## 6. CATEGORÍA E: DISPONIBILIDAD Y CONFIABILIDAD

### RNF-018: Resiliencia ante Fallos Transitorios de Conexión a Base de Datos
- **Código:** RNF-018
- **Categoría:** Confiabilidad - Base de Datos
- **Nombre:** Estrategia de reintentos automáticos con `EnableRetryOnFailure`
- **Descripción:** La conexión a la base de datos MySQL alojada en Aiven Cloud debe configurar reintentos automáticos de conexión ante fallos de red transitorios con un máximo de 5 reintentos y un retardo progresivo de hasta 10 segundos.
- **Justificación:** Previene caídas del servicio ante microcortes de red o mantenimiento programado de la infraestructura cloud de Aiven.
- **Criterio de Verificación:** Configuración de `DbContext` en `Program.cs`.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L271-L284).
- **Estado:** Implementado.

---

### RNF-019: Endpoint de Monitoreo de Salud (Health Check)
- **Código:** RNF-019
- **Categoría:** Disponibilidad - Monitoreo
- **Nombre:** Endpoint de Liveness Probe para orquestadores en la nube
- **Descripción:** La aplicación debe exponer un endpoint público y ligero en `GET /health` que retorne HTTP 200 con cuerpo `"Healthy"` en texto plano sin requerir autenticación ni realizar consultas pesadas.
- **Justificación:** Permite que las plataformas de despliegue en la nube (Northflank, Docker, Kubernetes) comprueben el estado operativo del contenedor y ejecuten reinicios automáticos si el proceso no responde.
- **Criterio de Verificación:** Mapeo de `/health` en `Program.cs`.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L530-L532).
- **Estado:** Implementado.

---

### RNF-020: Manejo Seguro de Excepciones y Pantallas de Error Personalizadas
- **Código:** RNF-020
- **Categoría:** Confiabilidad - Manejo de Errores
- **Nombre:** Captura global de errores no controlados
- **Descripción:** En entorno de producción (`!Environment.IsDevelopment()`), la aplicación debe redirigir los errores no controlados a `/Home/Error` mediante `UseExceptionHandler("/Home/Error")` y `UseHsts()`, impidiendo que los usuarios visualicen trazas del compilador o detalles internos.
- **Justificación:** Estabilidad de la aplicación y protección contra divulgación de código fuente.
- **Criterio de Verificación:** Configuración de middlewares en `Program.cs`.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L415-L425).
- **Estado:** Implementado.

---

## 7. CATEGORÍA F: MANTENIBILIDAD Y ARQUITECTURA

### RNF-021: Arquitectura Limpia basada en Patrón MVC y Separación de Responsabilidades
- **Código:** RNF-021
- **Categoría:** Mantenibilidad - Arquitectura
- **Nombre:** Estructura modular Modelo-Vista-Controlador con Inyección de Dependencias
- **Descripción:** El proyecto debe estructurar su código separando claramente la capa de presentación (Vistas Razor `.cshtml` y JavaScript en `wwwroot`), la capa de orquestación de negocio (Controladores `Controllers/`), la capa de lógica especializada (Servicios `Service/`) y la capa de acceso a datos (`Models/UsuarioContext.cs` y entidades).
- **Justificación:** Facilita la evolución del sistema, la incorporación de nuevas reglas de negocio y el mantenimiento correctivo sin efectos colaterales indeseados.
- **Criterio de Verificación:** Estructura de carpetas y registro de servicios mediante IoC (`AddScoped`, `AddSingleton`, `AddHttpClient`).
- **Evidencia Encontrada:** Inyección de dependencias en constructores de todos los controladores.
- **Estado:** Implementado.

---

### RNF-022: Suite Automatizada de Pruebas Unitarias y de Integración
- **Código:** RNF-022
- **Categoría:** Mantenibilidad - Pruebas y Calidad de Código
- **Nombre:** Cobertura de pruebas con xUnit y Moq
- **Descripción:** El repositorio debe incluir un proyecto de pruebas complementario (`TestTrabajoCredito.csproj`) con pruebas unitarias para validación de DNI, celulares, correos, OTP, ciclo de vida de sesiones, directivas CSP y el servicio de reCAPTCHA v3.
- **Justificación:** Garantiza la no-regresión de funcionalidades críticas ante futuras modificaciones o refactorizaciones de código.
- **Criterio de Verificación:** Ejecución de `dotnet test` y verificación de pruebas en `TestTrabajoCredito/`.
- **Evidencia Encontrada:** [RecaptchaServiceTests.cs](file:///d:/TrabajoCredito/TestTrabajoCredito/RecaptchaServiceTests.cs), [SecurityHeadersTests.cs](file:///d:/TrabajoCredito/TestTrabajoCredito/SecurityHeadersTests.cs).
- **Estado:** Implementado.

---

## 8. CATEGORÍA G: PORTABILIDAD Y DESPLIEGUE

### RNF-023: Compatibilidad Dual de Entornos: Localhost y Northflank
- **Código:** RNF-023
- **Categoría:** Portabilidad - Despliegue
- **Nombre:** Detección automática de entorno mediante `IWebHostEnvironment`
- **Descripción:** La aplicación debe autoconfigurar sus políticas de cookies, HSTS, reCAPTCHA y cabeceras según el entorno de ejecución:
  - En `Development` (Localhost): `CookieSecurePolicy.SameAsRequest`, reCAPTCHA en modo fallback permisivo si faltan claves, y HSTS desactivado para soportar HTTP local.
  - En `Production` (Northflank): `CookieSecurePolicy.Always`, reCAPTCHA estricto obligatorio, cabeceras HSTS activas con `max-age=31536000` y soporte para terminación TLS en balanceadores de carga a través de la cabecera `X-Forwarded-Proto`.
- **Justificación:** Permite a los desarrolladores trabajar localmente sin fricción técnica, mientras que el despliegue en la nube de Northflank opera bajo estándares de seguridad máximos sin requerir cambios manuales en el código.
- **Criterio de Verificación:** `builder.Environment.IsDevelopment()` en `Program.cs` y `RecaptchaService.cs`.
- **Evidencia Encontrada:** [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L246), [RecaptchaService.cs](file:///d:/TrabajoCredito/trabajo/Service/RecaptchaService.cs#L85-L100).
- **Estado:** Implementado.

---

### RNF-024: Externalización de Secretos y Cadenas de Conexión
- **Código:** RNF-024
- **Categoría:** Portabilidad y Seguridad - Configuración
- **Nombre:** Gestión desacoplada de credenciales mediante Variables de Entorno y User Secrets
- **Descripción:** Las credenciales de la base de datos (`cadenaSQL`), claves de correo SMTP (`EmailService`) y claves de seguridad (`RECAPTCHA_SECRET_KEY`) no deben estar incrustadas en el código fuente versionado en Git, sino cargadas mediante variables de entorno del sistema o el almacén seguro `.NET Secret Manager` (`dotnet user-secrets`).
- **Justificación:** Previene la filtración accidental de credenciales en repositorios de código y permite configurar entornos independientes de forma segura.
- **Criterio de Verificación:** `appsettings.json` con cadenas vacías por defecto y lectura de `IConfiguration` con fallback a variables de entorno.
- **Evidencia Encontrada:** [appsettings.json](file:///d:/TrabajoCredito/trabajo/appsettings.json), [Program.cs](file:///d:/TrabajoCredito/trabajo/Program.cs#L269), [RecaptchaService.cs](file:///d:/TrabajoCredito/trabajo/Service/RecaptchaService.cs#L36-L45).
- **Estado:** Implementado.
