using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;
using Xunit.Abstractions;
using trabajo.Controllers;
using trabajo.Models;
using trabajo.Service;

namespace TestTrabajoCredito
{
    public class CreditosTests
    {
        private readonly ITestOutputHelper _output;

        public CreditosTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private static object? ObtenerPropiedad(object? objeto, string nombrePropiedad)
        {
            if (objeto == null) return null;
            return objeto.GetType().GetProperty(nombrePropiedad)?.GetValue(objeto);
        }

        private AnalistaController CrearAnalistaController(UsuarioContext context, IServicioEvaluacionCrediticia? servicioEvaluacion = null)
        {
            var mockConfig = new Mock<IConfiguration>();
            var controller = new AnalistaController(context, mockConfig.Object, servicioEvaluacion ?? new ServicioEvaluacionCrediticia());
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
            return controller;
        }

        private LoginController CrearLoginController(UsuarioContext context)
        {
            var mockUsuarioService = new Mock<IusuarioServices>();
            var mockConfig = new Mock<IConfiguration>();
            var mockRecaptcha = new Mock<IRecaptchaService>();
            var servicioVoz = (ServicioEmbeddingVoz)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ServicioEmbeddingVoz));

            var controller = new LoginController(mockUsuarioService.Object, context, servicioVoz, mockConfig.Object, mockRecaptcha.Object);

            var claims = new List<Claim>
            {
                new Claim("Dni", "72527818"),
                new Claim(ClaimTypes.Role, "Cliente")
            };
            var identity = new ClaimsIdentity(claims, "TestAuth");
            var principal = new ClaimsPrincipal(identity);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal }
            };
            controller.TempData = new TempDataDictionary(
                controller.HttpContext,
                Mock.Of<ITempDataProvider>()
            );

            return controller;
        }

        [Fact]
        public void ProbarTodasLasValidacionesDeCreditos()
        {
            var runner = new EscenarioRunner(_output, "Evaluación Crediticia y Reglas de Negocio de Créditos");

            var servicio = new ServicioEvaluacionCrediticia();

            // 1. Cálculo de fórmulas financieras de evaluación crediticia
            runner.Evaluar(
                nombreEscenario: "Cálculo financiero: Ingreso neto, capacidad de pago y cuota mensual",
                datoEntrada: "Ingreso: 3000, Gastos: 1000, Monto: 5000, Plazo: 12 meses",
                esperado: "Neto: 2000, Capacidad: 900.00, Disponible: 9450.00, Interes: 500.00, Cuota: 458.33, Viable: True",
                accion: () =>
                {
                    var res = servicio.Evaluar(3000m, 1000m, 5000m, 12, 0, 1, 0, false);
                    return $"Neto: {res.IngresoNeto}, Capacidad: {res.CapacidadPago}, Disponible: {res.DisponiblePrestamo}, Interes: {res.InteresTotal}, Cuota: {res.CuotaMensual}, Viable: {res.EsCuotaViable}";
                });

            // 2. Sanitización de entradas financieras negativas y plazo cero
            runner.Evaluar(
                nombreEscenario: "Sanitización de montos negativos y corrección de plazo cero",
                datoEntrada: "Ingreso: -500, Gastos: -200, Monto: -1000, Plazo: 0",
                esperado: "Ingreso: 0, Gastos: 0, Monto: 0, Plazo: 1",
                accion: () =>
                {
                    var res = servicio.Evaluar(-500m, -200m, -1000m, 0, 0, 0, 0, false);
                    return $"Ingreso: {res.IngresoMensual}, Gastos: {res.GastosMensuales}, Monto: {res.MontoSolicitado}, Plazo: {res.PlazoMeses}";
                });

            // 3. Nivel de Riesgo CRÍTICO por Deudas Vencidas (Regla 1 de seguridad)
            runner.Evaluar(
                nombreEscenario: "Riesgo CRÍTICO por mora o deudas vencidas registradas",
                datoEntrada: "Deudas vencidas: 1",
                esperado: "Riesgo: CRÍTICO | Color: #ef4444 | Aprobable: False",
                accion: () =>
                {
                    var res = servicio.Evaluar(5000m, 1000m, 3000m, 10, 0, 2, 1, false);
                    return $"Riesgo: {res.NivelRiesgo} | Color: {res.ColorHex} | Aprobable: {res.EsAprobableOrdinario}";
                });

            // 4. Nivel de Riesgo ALTO por Deudas Activas sin Vencidas (Regla 2)
            runner.Evaluar(
                nombreEscenario: "Riesgo ALTO por deudas activas preexistentes en curso",
                datoEntrada: "Deudas activas: 1, Deudas vencidas: 0",
                esperado: "Riesgo: ALTO | Color: #f97316 | Aprobable: False",
                accion: () =>
                {
                    var res = servicio.Evaluar(5000m, 1000m, 3000m, 10, 1, 2, 0, true);
                    return $"Riesgo: {res.NivelRiesgo} | Color: {res.ColorHex} | Aprobable: {res.EsAprobableOrdinario}";
                });

            // 5. Nivel de Riesgo MEDIO por falta de historial previo (Regla 3)
            runner.Evaluar(
                nombreEscenario: "Riesgo MEDIO por cliente nuevo sin historial financiero previo",
                datoEntrada: "Deudas pagadas: 0, Deudas activas: 0, Deudas vencidas: 0",
                esperado: "Riesgo: MEDIO | Color: #eab308 | Aprobable: True",
                accion: () =>
                {
                    var res = servicio.Evaluar(4000m, 1500m, 3000m, 12, 0, 0, 0, false);
                    return $"Riesgo: {res.NivelRiesgo} | Color: {res.ColorHex} | Aprobable: {res.EsAprobableOrdinario}";
                });

            // 6. Nivel de Riesgo MEDIO por monto solicitado mayor al disponible (Regla 4)
            runner.Evaluar(
                nombreEscenario: "Riesgo MEDIO cuando monto solicitado excede el disponible estimado",
                datoEntrada: "Capacidad Disponible: 6300, Monto Solicitado: 8000",
                esperado: "Riesgo: MEDIO con advertencia de monto excedido",
                accion: () =>
                {
                    var res = servicio.Evaluar(2000m, 500m, 8000m, 24, 0, 3, 0, false);
                    bool tieneAdvertencia = res.Advertencias.Any(a => a.Contains("Monto excedido"));
                    return (res.NivelRiesgo == "MEDIO" && tieneAdvertencia)
                        ? "Riesgo: MEDIO con advertencia de monto excedido"
                        : $"Riesgo: {res.NivelRiesgo}";
                });

            // 7. Nivel de Riesgo BAJO por historial solvente y monto dentro de capacidad (Regla 5)
            runner.Evaluar(
                nombreEscenario: "Riesgo BAJO con solvencia óptima e historial limpio",
                datoEntrada: "Deudas pagadas: 2, Sin moras, Monto dentro de capacidad",
                esperado: "Riesgo: BAJO | Color: #22c55e | Aprobable: True",
                accion: () =>
                {
                    var res = servicio.Evaluar(4000m, 1000m, 5000m, 12, 0, 2, 0, false);
                    return $"Riesgo: {res.NivelRiesgo} | Color: {res.ColorHex} | Aprobable: {res.EsAprobableOrdinario}";
                });

            // 8. Detección de inconsistencia declarativa (ocultamiento de créditos)
            runner.Evaluar(
                nombreEscenario: "Detección de inconsistencia: Declara no tener créditos pero registra deudas activas",
                datoEntrada: "declaroOtrosCreditos=false, deudasActivas=1",
                esperado: "Inconsistencia: True",
                accion: () =>
                {
                    var res = servicio.Evaluar(3000m, 1000m, 2000m, 6, 1, 0, 0, false);
                    return $"Inconsistencia: {res.TieneInconsistenciaDeclarativa}";
                });

            // 9. Consolidación de deudas internas CrediPlus con historial externo
            runner.Evaluar(
                nombreEscenario: "Consolidación de deudas internas CrediPlus con historial crediticio",
                datoEntrada: "Deudas pagadas externas: 1, Internas: 1 -> Total pagadas: 2",
                esperado: "Activas: 1, Pagadas: 2, Vencidas: 1, Riesgo: CRÍTICO",
                accion: () =>
                {
                    var res = servicio.Evaluar(
                        ingresoMensual: 4000m,
                        gastosMensuales: 1000m,
                        montoSolicitado: 2000m,
                        plazoMeses: 6,
                        deudasActivas: 0,
                        deudasPagadas: 1,
                        deudasVencidas: 0,
                        declaroOtrosCreditos: false,
                        totalFilasHistorialDetallado: -1,
                        deudasCrediPlusActivas: 1,
                        deudasCrediPlusPagadas: 1,
                        deudasCrediPlusVencidas: 1
                    );
                    return $"Activas: {res.DeudasActivas}, Pagadas: {res.DeudasPagadas}, Vencidas: {res.DeudasVencidas}, Riesgo: {res.NivelRiesgo}";
                });

            // 10. Bloqueo de aprobación para solicitudes no pendientes (ej. ya rechazada)
            runner.Evaluar(
                nombreEscenario: "Rechazo de aprobación a solicitudes en estado inválido (ya Rechazada)",
                datoEntrada: "Solicitud con Estado: 'Rechazado'",
                esperado: "Bloqueado: La solicitud no admite aprobación ordinaria",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);

                    var usuario = new Usuario
                    {
                        Id = 1,
                        Nombre = "Juan",
                        Apellido = "Pérez",
                        Dni = "11223344",
                        Correo = "juan@gmail.com",
                        Celular = "911223344",
                        Genero = "Masculino",
                        Rol = "Cliente",
                        clave = "hash"
                    };
                    context.Usuario.Add(usuario);

                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 50,
                        NumeroSolicitud = "0050",
                        MontoSolicitado = 2000m,
                        PlazoMeses = 6,
                        Estado = "Rechazado",
                        Usuario_Id_Usuario = 1,
                        USUARIO = usuario
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);
                    context.SaveChanges();

                    var controller = CrearAnalistaController(context);
                    var res = controller.AprobarSolicitud(50, "Aprobando rechazada", "Bajo");
                    var json = (JsonResult)res;
                    bool success = (bool)(ObtenerPropiedad(json.Value, "success") ?? true);
                    string? msg = (string?)ObtenerPropiedad(json.Value, "mensaje");

                    return (!success && (msg?.Contains("no admite aprobación ordinaria") ?? false))
                        ? "Bloqueado: La solicitud no admite aprobación ordinaria"
                        : "Aprobado indebidamente";
                });

            // 11. Bloqueo de seguridad: No se puede aprobar solicitud con riesgo CRÍTICO
            runner.Evaluar(
                nombreEscenario: "Bloqueo estricto de seguridad: Prohibido aprobar solicitudes con riesgo CRÍTICO",
                datoEntrada: "Solicitud de cliente con riesgo CRÍTICO por deudas vencidas",
                esperado: "Bloqueado: BLOQUEO DE SEGURIDAD: No se puede aprobar una solicitud con nivel de riesgo CRÍTICO",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);

                    var usuario = new Usuario
                    {
                        Id = 10,
                        Nombre = "Carlos",
                        Apellido = "Mendoza",
                        Dni = "44556677",
                        Correo = "carlos@gmail.com",
                        Celular = "988776655",
                        Rol = "Cliente",
                        Genero = "Masculino",
                        clave = "hash"
                    };
                    context.Usuario.Add(usuario);

                    var perfil = new PerfilFinanciero
                    {
                        Id_PerfilFinanciero = 10,
                        IngresoMensual = 4000m,
                        EgresoMensual = 1000m,
                        MotivoPrestamo = "Negocio",
                        Ocupacion = "Comerciante",
                        SOLICITUD_CREDITO_Id_Solicitud = 100
                    };
                    context.PERFIL_FINANCIERO.Add(perfil);

                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 100,
                        NumeroSolicitud = "0100",
                        MontoSolicitado = 3000m,
                        PlazoMeses = 12,
                        InteresEstimado = 10,
                        Estado = "Pendiente",
                        Usuario_Id_Usuario = 10,
                        USUARIO = usuario,
                        PERFIL_FINANCIERO = perfil
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);

                    context.RESUMEN_CREDITICIO.Add(new ResumenCredito
                    {
                        Usuario_Id = 10,
                        DeudasActivas = 0,
                        DeudasPagadas = 1,
                        DeudasVencidas = 1
                    });
                    context.SaveChanges();

                    var controller = CrearAnalistaController(context);
                    var res = controller.AprobarSolicitud(100, "Forzar aprobación", "Critico");
                    var json = (JsonResult)res;
                    bool success = (bool)(ObtenerPropiedad(json.Value, "success") ?? true);
                    string? msg = (string?)ObtenerPropiedad(json.Value, "mensaje");

                    return (!success && (msg?.Contains("BLOQUEO DE SEGURIDAD: No se puede aprobar una solicitud con nivel de riesgo CRÍTICO") ?? false))
                        ? "Bloqueado: BLOQUEO DE SEGURIDAD: No se puede aprobar una solicitud con nivel de riesgo CRÍTICO"
                        : "Aprobado indebidamente";
                });

            // 12. Aprobación ordinaria exitosa con cliente solvente y riesgo bajo
            runner.Evaluar(
                nombreEscenario: "Aprobación exitosa: Transición de estado a 'Aprobado' y generación de cronograma",
                datoEntrada: "Solicitud Pendiente, Monto: 6000, Plazo: 6 meses, Historial limpio",
                esperado: "Aprobado exitoso: Estado 'Aprobado' con cronograma generado",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);

                    var usuario = new Usuario
                    {
                        Id = 20,
                        Nombre = "Elena",
                        Apellido = "Ríos",
                        Dni = "55667788",
                        Correo = "elena@gmail.com",
                        Celular = "977889900",
                        Rol = "Cliente",
                        Genero = "Femenino",
                        clave = "hash"
                    };
                    context.Usuario.Add(usuario);

                    var perfil = new PerfilFinanciero
                    {
                        Id_PerfilFinanciero = 20,
                        IngresoMensual = 6000m,
                        EgresoMensual = 1000m,
                        MotivoPrestamo = "Construcción",
                        Ocupacion = "Ingeniero",
                        SOLICITUD_CREDITO_Id_Solicitud = 200
                    };
                    context.PERFIL_FINANCIERO.Add(perfil);

                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 200,
                        NumeroSolicitud = "0200",
                        MontoSolicitado = 6000m,
                        PlazoMeses = 6,
                        InteresEstimado = 10m,
                        Estado = "Pendiente",
                        Usuario_Id_Usuario = 20,
                        USUARIO = usuario,
                        PERFIL_FINANCIERO = perfil
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);

                    context.RESUMEN_CREDITICIO.Add(new ResumenCredito
                    {
                        Usuario_Id = 20,
                        DeudasActivas = 0,
                        DeudasPagadas = 2,
                        DeudasVencidas = 0
                    });
                    context.SaveChanges();

                    var controller = CrearAnalistaController(context);
                    var res = controller.AprobarSolicitud(200, "Aprobación solvente", "Bajo");
                    var json = (JsonResult)res;
                    bool success = (bool)(ObtenerPropiedad(json.Value, "success") ?? false);

                    var solEnDb = context.SOLICITUD_CREDITO.Find(200);
                    var cronograma = context.CRONOGRAMA.FirstOrDefault(c => c.SOLICITUD_CREDITO_Id_Solicitud == 200);

                    return (success && solEnDb?.Estado == "Aprobado" && cronograma != null)
                        ? "Aprobado exitoso: Estado 'Aprobado' con cronograma generado"
                        : "Error en aprobación";
                });

            // ==========================================
            // BLINDAJE SERVER-SIDE CONTRA MANIPULACIÓN DOM (F12)
            // ==========================================

            // Helper para registrar un cliente de prueba en la BD en memoria
            Action<UsuarioContext> asegurarClientePrueba = (ctx) =>
            {
                if (!ctx.Usuario.Any(u => u.Dni == "72527818"))
                {
                    ctx.Usuario.Add(new Usuario
                    {
                        Id = 1,
                        Nombre = "Rafael",
                        Apellido = "Rosales",
                        Dni = "72527818",
                        Correo = "xlaforosalespapuico@gmail.com",
                        Celular = "981999121",
                        Rol = "Cliente",
                        EstadoActivo = true,
                        clave = "$2a$12$eXampleHashCrediPlus2026SecureBcryptHashValuePadding60"
                    });
                    ctx.SaveChanges();
                }
            };

            // Escenario 16: Blindaje DOM - Monto inferior a S/ 1,000
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de monto inferior al mínimo permitido (S/ 500)",
                datoEntrada: "Monto: 500, Plazo: 12",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarSolicitudCredito(
                        montoSolicitado: 500m,
                        plazoMeses: 12,
                        ingresoMensual: 3000m,
                        egresoMensual: 1000m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "Transferencia Bancaria",
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-12345678-0-12",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    var redirect = Assert.IsType<RedirectToActionResult>(res);
                    string? mensaje = controller.TempData["Mensaje"]?.ToString();
                    return redirect.ActionName == "SolicitarCredito" && mensaje != null && mensaje.Contains("monto solicitado debe estar entre");
                });

            // Escenario 17: Blindaje DOM - Monto superior a S/ 50,000 (manipulación con DevTools)
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de monto superior al máximo permitido (S/ 70,000)",
                datoEntrada: "Monto: 70000, Plazo: 24",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarSolicitudCredito(
                        montoSolicitado: 70000m,
                        plazoMeses: 24,
                        ingresoMensual: 10000m,
                        egresoMensual: 2000m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "Transferencia Bancaria",
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-12345678-0-12",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    var redirect = Assert.IsType<RedirectToActionResult>(res);
                    string? mensaje = controller.TempData["Mensaje"]?.ToString();
                    return redirect.ActionName == "SolicitarCredito" && mensaje != null && mensaje.Contains("monto solicitado debe estar entre");
                });

            // Escenario 18: Blindaje DOM - Plazo no permitido (ej. 10 meses)
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de plazo no admitido en políticas (10 meses)",
                datoEntrada: "Plazo: 10 meses",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarSolicitudCredito(
                        montoSolicitado: 5000m,
                        plazoMeses: 10,
                        ingresoMensual: 3000m,
                        egresoMensual: 1000m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "Transferencia Bancaria",
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-12345678-0-12",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    var redirect = Assert.IsType<RedirectToActionResult>(res);
                    string? mensaje = controller.TempData["Mensaje"]?.ToString();
                    return redirect.ActionName == "SolicitarCredito" && mensaje != null && mensaje.Contains("plazo seleccionado no es válido");
                });

            // Escenario 19: Blindaje DOM - Ingreso mensual cero o negativo
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de ingreso mensual menor o igual a cero (S/ 0)",
                datoEntrada: "Ingreso: 0, Egreso: 500",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarSolicitudCredito(
                        montoSolicitado: 5000m,
                        plazoMeses: 12,
                        ingresoMensual: 0m,
                        egresoMensual: 500m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "Transferencia Bancaria",
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-12345678-0-12",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    var redirect = Assert.IsType<RedirectToActionResult>(res);
                    string? mensaje = controller.TempData["Mensaje"]?.ToString();
                    return redirect.ActionName == "SolicitarCredito" && mensaje != null && mensaje.Contains("ingreso mensual debe ser mayor a cero");
                });

            // Escenario 20: Blindaje DOM - Egreso mensual negativo
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de egreso mensual negativo (S/ -200)",
                datoEntrada: "Ingreso: 3000, Egreso: -200",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarSolicitudCredito(
                        montoSolicitado: 5000m,
                        plazoMeses: 12,
                        ingresoMensual: 3000m,
                        egresoMensual: -200m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "Transferencia Bancaria",
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-12345678-0-12",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    var redirect = Assert.IsType<RedirectToActionResult>(res);
                    string? mensaje = controller.TempData["Mensaje"]?.ToString();
                    return redirect.ActionName == "SolicitarCredito" && mensaje != null && mensaje.Contains("egreso mensual no puede ser un valor negativo");
                });

            // Escenario 21: Blindaje DOM - Egreso superior o igual al ingreso
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de egreso superior al ingreso (Ingreso S/ 1,500 vs Egreso S/ 2,000)",
                datoEntrada: "Ingreso: 1500, Egreso: 2000",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarSolicitudCredito(
                        montoSolicitado: 5000m,
                        plazoMeses: 12,
                        ingresoMensual: 1500m,
                        egresoMensual: 2000m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "Transferencia Bancaria",
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-12345678-0-12",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    var redirect = Assert.IsType<RedirectToActionResult>(res);
                    string? mensaje = controller.TempData["Mensaje"]?.ToString();
                    return redirect.ActionName == "SolicitarCredito" && mensaje != null && mensaje.Contains("ingreso mensual debe ser estrictamente superior");
                });

            // Escenario 22: Blindaje DOM - Campos de método de pago faltantes
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo por omisión de campos bancarios obligatorios",
                datoEntrada: "Campos de cuenta vacíos",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarSolicitudCredito(
                        montoSolicitado: 5000m,
                        plazoMeses: 12,
                        ingresoMensual: 3000m,
                        egresoMensual: 1000m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "", // Vacío
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-12345678-0-12",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    var redirect = Assert.IsType<RedirectToActionResult>(res);
                    string? mensaje = controller.TempData["Mensaje"]?.ToString();
                    return redirect.ActionName == "SolicitarCredito" && mensaje != null && mensaje.Contains("método de pago son obligatorios");
                });

            // Escenario 22.1: Registro exitoso con ExecutionStrategy (MySqlRetryingExecutionStrategy compatible)
            runner.Evaluar(
                nombreEscenario: "Persistencia atómica: RegistrarSolicitudCredito guarda solicitud y registros dependientes",
                datoEntrada: "Solicitud válida: Monto S/ 5,000, Plazo 12",
                esperado: "Guardado: True, MetodoGuardado: True, PerfilGuardado: True, HistorialGuardado: True",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarSolicitudCredito(
                        montoSolicitado: 5000m,
                        plazoMeses: 12,
                        ingresoMensual: 4000m,
                        egresoMensual: 1000m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "Transferencia Bancaria",
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-99999999-0-99",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    var sol = context.SOLICITUD_CREDITO.FirstOrDefault(s => s.Usuario_Id_Usuario == 1);
                    bool solGuardada = sol != null && sol.Estado == "Pendiente" && sol.MontoSolicitado == 5000m;

                    bool metodoGuardado = sol != null && context.METODO_PAGO_SOLICITUD.Any(m => m.SOLICITUD_CREDITO_Id_Solicitud == sol.Id_Solicitud && m.NumeroCuentaPago == "191-99999999-0-99");
                    bool perfilGuardado = sol != null && context.PERFIL_FINANCIERO.Any(p => p.SOLICITUD_CREDITO_Id_Solicitud == sol.Id_Solicitud && p.IngresoMensual == 4000m);
                    bool histGuardado = sol != null && context.HISTORIAL_ESTADO.Any(h => h.SOLICITUD_CREDITO_Id_Solicitud == sol.Id_Solicitud && h.EstadoActual == "Pendiente");

                    return $"Guardado: {solGuardada}, MetodoGuardado: {metodoGuardado}, PerfilGuardado: {perfilGuardado}, HistorialGuardado: {histGuardado}";
                });

            // Escenario 22.2: Prevención de duplicados con ExecutionStrategy
            runner.Evaluar(
                nombreEscenario: "Prevención de duplicidad: Rechazo si el cliente ya tiene solicitud activa",
                datoEntrada: "Cliente con solicitud 'Pendiente' existente",
                esperado: "Rechazado: True, TotalSolicitudes: 1",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);

                    var controller = CrearLoginController(context);

                    // Primera solicitud válida
                    controller.RegistrarSolicitudCredito(
                        montoSolicitado: 5000m,
                        plazoMeses: 12,
                        ingresoMensual: 4000m,
                        egresoMensual: 1000m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "Transferencia Bancaria",
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-11111111-0-11",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    // Segunda solicitud (intento duplicado)
                    var resDuplicado = controller.RegistrarSolicitudCredito(
                        montoSolicitado: 10000m,
                        plazoMeses: 24,
                        ingresoMensual: 5000m,
                        egresoMensual: 1500m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: "",
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Negocio",
                        metodoPago: "Transferencia Bancaria",
                        entidadPago: "BCP",
                        numeroCuentaPago: "191-22222222-0-22",
                        titularCuenta: "Rafael Rosales"
                    ).GetAwaiter().GetResult();

                    var redirect = Assert.IsType<RedirectToActionResult>(resDuplicado);
                    bool rechazado = redirect.ActionName == "DashboardCliente" && controller.TempData["Mensaje"] != null;
                    int total = context.SOLICITUD_CREDITO.Count(s => s.Usuario_Id_Usuario == 1);

                    return $"Rechazado: {rechazado}, TotalSolicitudes: {total}";
                });

            // Escenario 23: Blindaje DOM/API - Edición de solicitud con plazo no permitido
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de edición con plazo no permitido (15 meses)",
                datoEntrada: "Plazo: 15",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);
                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 10,
                        NumeroSolicitud = "SOL-TEST-010",
                        Usuario_Id_Usuario = 1,
                        MontoSolicitado = 5000m,
                        PlazoMeses = 12,
                        Estado = "En Evaluación",
                        FechaSolicitud = DateTime.UtcNow
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);
                    context.SaveChanges();

                    var controller = CrearLoginController(context);
                    var res = controller.EditarSolicitud(10, 6000m, 15);
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    var ok = ObtenerPropiedad(jsonRes.Value, "ok") as bool?;
                    var mensaje = ObtenerPropiedad(jsonRes.Value, "mensaje") as string;
                    return ok == false && mensaje != null && mensaje.Contains("plazo seleccionado no es válido");
                });

            // Escenario 24: Blindaje DOM/API - Cancelación con crédito en estado no aprobado
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de cancelación sobre crédito en estado 'Pendiente'",
                datoEntrada: "Estado: Pendiente, Monto: 0",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);
                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 20,
                        NumeroSolicitud = "SOL-TEST-020",
                        Usuario_Id_Usuario = 1,
                        MontoSolicitado = 5000m,
                        PlazoMeses = 12,
                        Estado = "Pendiente",
                        FechaSolicitud = DateTime.UtcNow
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);
                    context.SaveChanges();

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarCancelacion(20, 0m, "Transferencia", "OP-123", "Ya no necesito el préstamo");
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    var ok = ObtenerPropiedad(jsonRes.Value, "ok") as bool?;
                    var mensaje = ObtenerPropiedad(jsonRes.Value, "mensaje") as string;
                    return ok == false && mensaje != null && mensaje.Contains("Solo se puede solicitar cancelación sobre créditos aprobados");
                });

            // Escenario 25: Blindaje DOM/API - Pago de cuota con monto no positivo
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de pago de cuota con monto <= 0",
                datoEntrada: "MontoPagado: -50",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);
                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 30,
                        NumeroSolicitud = "SOL-TEST-030",
                        Usuario_Id_Usuario = 1,
                        MontoSolicitado = 5000m,
                        PlazoMeses = 12,
                        Estado = "Aprobado",
                        FechaSolicitud = DateTime.UtcNow
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);
                    var cuota = new Cuota
                    {
                        Id_Cuota = 101,
                        SOLICITUD_CREDITO_Id_Solicitud = 30,
                        NumeroCuota = 1,
                        MontoCuota = 450m,
                        Estado = "Pendiente",
                        FechaVencimiento = DateTime.UtcNow.AddDays(15),
                        FechaLimitePago = DateTime.UtcNow.AddDays(15),
                        SOLICITUD_CREDITO = solicitud
                    };
                    context.CUOTA.Add(cuota);
                    context.SaveChanges();

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarPagoCuota(101, -50m, "BCP", "BCP", "OP-999");
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    var ok = ObtenerPropiedad(jsonRes.Value, "ok") as bool?;
                    var mensaje = ObtenerPropiedad(jsonRes.Value, "mensaje") as string;
                    return ok == false && mensaje != null && mensaje.Contains("monto pagado debe ser mayor a cero");
                });

            // Escenario 26: Blindaje Analista - GuardarPerfilFinanciero rechaza plazo no permitido
            runner.Evaluar(
                nombreEscenario: "Blindaje Analista: Rechazo de perfil financiero con plazo inválido (13 meses)",
                datoEntrada: "Plazo: 13 meses",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);
                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 40,
                        NumeroSolicitud = "SOL-TEST-040",
                        Usuario_Id_Usuario = 1,
                        MontoSolicitado = 5000m,
                        PlazoMeses = 12,
                        Estado = "Pendiente",
                        FechaSolicitud = DateTime.UtcNow
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);
                    context.SaveChanges();

                    var controller = CrearAnalistaController(context);
                    var res = controller.GuardarPerfilFinanciero(40, 5000m, 13, 3000m, 1000m);
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    var ok = ObtenerPropiedad(jsonRes.Value, "ok") as bool?;
                    var mensaje = ObtenerPropiedad(jsonRes.Value, "mensaje") as string;
                    return ok == false && mensaje != null && mensaje.Contains("plazo seleccionado no es válido");
                });

            // Escenario 27: Blindaje DOM/API - Inmutabilidad de Crédito Aprobado
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de edición sobre crédito en estado 'Aprobado'",
                datoEntrada: "Estado: Aprobado, Monto: 7000, Plazo: 24",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);
                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 50,
                        NumeroSolicitud = "SOL-TEST-050",
                        Usuario_Id_Usuario = 1,
                        MontoSolicitado = 5000m,
                        PlazoMeses = 12,
                        Estado = "Aprobado",
                        FechaSolicitud = DateTime.UtcNow
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);
                    context.SaveChanges();

                    var controller = CrearLoginController(context);
                    var res = controller.EditarSolicitud(50, 7000m, 24);
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    var ok = ObtenerPropiedad(jsonRes.Value, "ok") as bool?;
                    var mensaje = ObtenerPropiedad(jsonRes.Value, "mensaje") as string;
                    return ok == false && mensaje != null && mensaje.Contains("No puedes editar esta solicitud en su estado actual");
                });

            // Escenario 28: Blindaje DOM/API - Control de Importe de Cuota (Anti-pago parcial de céntimos)
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: Rechazo de pago con importe menor al de la cuota (S/ 0.50 vs S/ 450.00)",
                datoEntrada: "MontoCuota: 450, MontoPagado: 0.50",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);
                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 60,
                        NumeroSolicitud = "SOL-TEST-060",
                        Usuario_Id_Usuario = 1,
                        MontoSolicitado = 5000m,
                        PlazoMeses = 12,
                        Estado = "Aprobado",
                        FechaSolicitud = DateTime.UtcNow
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);
                    var cuota = new Cuota
                    {
                        Id_Cuota = 201,
                        SOLICITUD_CREDITO_Id_Solicitud = 60,
                        NumeroCuota = 1,
                        MontoCuota = 450m,
                        Estado = "Pendiente",
                        FechaVencimiento = DateTime.UtcNow.AddDays(15),
                        FechaLimitePago = DateTime.UtcNow.AddDays(15),
                        SOLICITUD_CREDITO = solicitud
                    };
                    context.CUOTA.Add(cuota);
                    context.SaveChanges();

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarPagoCuota(201, 0.50m, "BCP", "BCP", "OP-111");
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    var ok = ObtenerPropiedad(jsonRes.Value, "ok") as bool?;
                    var mensaje = ObtenerPropiedad(jsonRes.Value, "mensaje") as string;
                    return ok == false && mensaje != null && mensaje.Contains("no puede ser menor al monto de la cuota");
                });

            // Escenario 29: Blindaje Analista - No-mutación en GET GestionDePago (Idempotencia)
            runner.Evaluar(
                nombreEscenario: "Blindaje Analista: Invocación GET de GestionDePago no auto-aprueba pagos pendientes",
                datoEntrada: "PAGO_CUOTA: Pendiente validación",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context);
                    var solicitud = new SolicitudCredito
                    {
                        Id_Solicitud = 70,
                        NumeroSolicitud = "SOL-TEST-070",
                        Usuario_Id_Usuario = 1,
                        MontoSolicitado = 5000m,
                        PlazoMeses = 12,
                        Estado = "Aprobado",
                        FechaSolicitud = DateTime.UtcNow
                    };
                    context.SOLICITUD_CREDITO.Add(solicitud);
                    var cuota = new Cuota
                    {
                        Id_Cuota = 301,
                        SOLICITUD_CREDITO_Id_Solicitud = 70,
                        NumeroCuota = 1,
                        MontoCuota = 450m,
                        Estado = "Pendiente aprobación",
                        FechaVencimiento = DateTime.UtcNow.AddDays(15),
                        FechaLimitePago = DateTime.UtcNow.AddDays(15),
                        SOLICITUD_CREDITO = solicitud
                    };
                    context.CUOTA.Add(cuota);
                    var pago = new prestamoscreditos.Models.PagoCuota
                    {
                        Id_PagoCuota = 501,
                        Id_Cuota = 301,
                        MontoPagado = 450m,
                        MetodoPago = "Transferencia",
                        EntidadPago = "BCP",
                        CodigoOperacion = "OP-777",
                        FechaPago = DateTime.UtcNow,
                        Estado = "Pendiente validación"
                    };
                    context.PAGO_CUOTA.Add(pago);
                    context.SaveChanges();

                    var controller = CrearAnalistaController(context);
                    var res = controller.GestionDePago();

                    // Comprobar que en la base de datos el pago siga en 'Pendiente validación' y NO haya mutado a 'Aprobado'
                    var pagoDb = context.PAGO_CUOTA.First(p => p.Id_PagoCuota == 501);
                    var cuotaDb = context.CUOTA.First(c => c.Id_Cuota == 301);

                    return pagoDb.Estado == "Pendiente validación" && cuotaDb.Estado == "Pendiente aprobación";
                });

            // Escenario 30: Blindaje DOM/API - Anti-IDOR en ObtenerInfoSolicitud
            runner.Evaluar(
                nombreEscenario: "Blindaje DOM: ObtenerInfoSolicitud rechaza ID de solicitud perteneciente a otro cliente",
                datoEntrada: "IdSolicitud: 999 (Ajena)",
                esperado: true,
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .Options;
                    using var context = new UsuarioContext(options);
                    asegurarClientePrueba(context); // Cliente ID = 1
                    var solicitudAjena = new SolicitudCredito
                    {
                        Id_Solicitud = 999,
                        NumeroSolicitud = "SOL-TEST-999",
                        Usuario_Id_Usuario = 99, // Otro usuario
                        MontoSolicitado = 5000m,
                        PlazoMeses = 12,
                        Estado = "En Evaluación",
                        FechaSolicitud = DateTime.UtcNow
                    };
                    context.SOLICITUD_CREDITO.Add(solicitudAjena);
                    context.SaveChanges();

                    var controller = CrearLoginController(context);
                    var res = controller.ObtenerInfoSolicitud(999);
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    var analista = ObtenerPropiedad(jsonRes.Value, "analista") as string;
                    var correo = ObtenerPropiedad(jsonRes.Value, "correo") as string;

                    return string.IsNullOrEmpty(analista) && string.IsNullOrEmpty(correo);
                });

            runner.VerificarTodosAprobados();
        }

        [Fact]
        public void ProbarSeguridadYAntiTamperingRegistrarCancelacion()
        {
            var runner = new EscenarioRunner(_output, "V-01: Client-Side Tampering / F12 en RegistrarCancelacion");

            Action<UsuarioContext> asegurarCliente = (ctx) =>
            {
                if (!ctx.Usuario.Any(u => u.Dni == "72527818"))
                {
                    ctx.Usuario.Add(new Usuario
                    {
                        Id = 1,
                        Nombre = "Rafael",
                        Apellido = "Rosales",
                        Dni = "72527818",
                        Correo = "xlaforosalespapuico@gmail.com",
                        Celular = "981999121",
                        Rol = "Cliente",
                        EstadoActivo = true,
                        clave = "$2a$12$eXampleHashCrediPlus2026SecureBcryptHashValuePadding60"
                    });
                    ctx.SaveChanges();
                }
            };

            // Helper para preparar solicitud aprobada
            Func<UsuarioContext, int, decimal, SolicitudCredito> prepararSolicitudAprobada = (ctx, id, montoSolicitado) =>
            {
                var sol = new SolicitudCredito
                {
                    Id_Solicitud = id,
                    NumeroSolicitud = $"SOL-TEST-{id}",
                    Usuario_Id_Usuario = 1,
                    MontoSolicitado = montoSolicitado,
                    PlazoMeses = 12,
                    InteresEstimado = 500m,
                    Estado = "Aprobado",
                    FechaSolicitud = DateTime.UtcNow
                };
                ctx.SOLICITUD_CREDITO.Add(sol);

                // Cuotas asociadas
                decimal capitalCuota = Math.Round(montoSolicitado / 12, 2);
                for (int i = 1; i <= 12; i++)
                {
                    ctx.CUOTA.Add(new Cuota
                    {
                        Id_Cuota = id * 100 + i,
                        NumeroCuota = i,
                        SOLICITUD_CREDITO_Id_Solicitud = id,
                        MontoCuota = capitalCuota + 41.67m,
                        Capital = (i == 12) ? montoSolicitado - (capitalCuota * 11) : capitalCuota,
                        Interes = 41.67m,
                        Estado = "Pendiente",
                        FechaVencimiento = DateTime.UtcNow.AddMonths(i),
                        FechaLimitePago = DateTime.UtcNow.AddMonths(i).AddDays(5)
                    });
                }
                ctx.SaveChanges();
                return sol;
            };

            // Escenario 1: Monto inferior al saldo real -> rechazado
            runner.Evaluar(
                nombreEscenario: "1. Rechazo de monto inferior al saldo real de liquidación",
                datoEntrada: "Saldo real: S/ 5,000.00 | Monto enviado: S/ 2,500.00",
                esperado: "ok: False",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
                    using var context = new UsuarioContext(options);
                    asegurarCliente(context);
                    prepararSolicitudAprobada(context, 101, 5000m);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarCancelacion(101, 2500m, "Transferencia", "OP-101", "Cancelación");
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    bool ok = (bool)(ObtenerPropiedad(jsonRes.Value, "ok") ?? true);

                    return $"ok: {ok}";
                });

            // Escenario 2: Monto superior al saldo real -> rechazado
            runner.Evaluar(
                nombreEscenario: "2. Rechazo de monto superior al saldo real de liquidación",
                datoEntrada: "Saldo real: S/ 5,000.00 | Monto enviado: S/ 6,000.00",
                esperado: "ok: False",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
                    using var context = new UsuarioContext(options);
                    asegurarCliente(context);
                    prepararSolicitudAprobada(context, 102, 5000m);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarCancelacion(102, 6000m, "Transferencia", "OP-102", "Cancelación");
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    bool ok = (bool)(ObtenerPropiedad(jsonRes.Value, "ok") ?? true);

                    return $"ok: {ok}";
                });

            // Escenario 3: Monto cero o negativo -> rechazado
            runner.Evaluar(
                nombreEscenario: "3. Rechazo de monto cero o negativo",
                datoEntrada: "Monto enviado: S/ -50.00",
                esperado: "ok: False",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
                    using var context = new UsuarioContext(options);
                    asegurarCliente(context);
                    prepararSolicitudAprobada(context, 103, 5000m);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarCancelacion(103, -50m, "Transferencia", "OP-103", "Cancelación");
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    bool ok = (bool)(ObtenerPropiedad(jsonRes.Value, "ok") ?? true);

                    return $"ok: {ok}";
                });

            // Escenario 4: Modificación del monto desde F12 (Tampering a S/ 1.00) -> rechazado por servidor
            runner.Evaluar(
                nombreEscenario: "4. Tampering F12: Intento de cancelar deuda de S/ 5,000.00 con S/ 1.00",
                datoEntrada: "Saldo real DB: S/ 5,000.00 | Monto alterado en DOM/Network: S/ 1.00",
                esperado: "ok: False, EstadoSolicitud: Aprobado, PagosCreados: 0",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
                    using var context = new UsuarioContext(options);
                    asegurarCliente(context);
                    prepararSolicitudAprobada(context, 104, 5000m);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarCancelacion(104, 1.00m, "Transferencia", "OP-HACK", "Cancelación F12");
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    bool ok = (bool)(ObtenerPropiedad(jsonRes.Value, "ok") ?? true);

                    var solDb = context.SOLICITUD_CREDITO.First(s => s.Id_Solicitud == 104);
                    int pagosCount = context.PAGO_CANCELACION.Count(p => p.SOLICITUD_CREDITO_Id_Solicitud == 104);

                    return $"ok: {ok}, EstadoSolicitud: {solDb.Estado}, PagosCreados: {pagosCount}";
                });

            // Escenario 5: Cancelar crédito perteneciente a otro usuario (IDOR) -> rechazado
            runner.Evaluar(
                nombreEscenario: "5. Anti-IDOR: Rechazo de solicitud perteneciente a otro cliente",
                datoEntrada: "Solicitud de Cliente ID 99 | Petición ejecutada por Cliente ID 1",
                esperado: "ok: False",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
                    using var context = new UsuarioContext(options);
                    asegurarCliente(context);

                    // Solicitud de otro usuario
                    var solAjena = new SolicitudCredito
                    {
                        Id_Solicitud = 105,
                        NumeroSolicitud = "SOL-TEST-105",
                        Usuario_Id_Usuario = 99,
                        MontoSolicitado = 3000m,
                        PlazoMeses = 6,
                        Estado = "Aprobado",
                        FechaSolicitud = DateTime.UtcNow
                    };
                    context.SOLICITUD_CREDITO.Add(solAjena);
                    context.SaveChanges();

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarCancelacion(105, 3000m, "Transferencia", "OP-105", "Cancelación Ajena");
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    bool ok = (bool)(ObtenerPropiedad(jsonRes.Value, "ok") ?? true);

                    return $"ok: {ok}";
                });

            // Escenario 6: Duplicar cancelación para el mismo crédito -> rechazado
            runner.Evaluar(
                nombreEscenario: "6. Anti-Duplicados: Rechazo de cancelación si ya existe una pendiente",
                datoEntrada: "Solicitud ya en 'Pendiente cancelación' con PagoCancelacion existente",
                esperado: "ok: False",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
                    using var context = new UsuarioContext(options);
                    asegurarCliente(context);
                    prepararSolicitudAprobada(context, 106, 5000m);

                    var controller = CrearLoginController(context);

                    // Primera cancelación válida
                    var res1 = controller.RegistrarCancelacion(106, 5000m, "Transferencia", "OP-FIRST", "Cancelación 1");
                    var jsonRes1 = Assert.IsType<JsonResult>(res1);
                    bool ok1 = (bool)(ObtenerPropiedad(jsonRes1.Value, "ok") ?? false);

                    // Segunda cancelación (duplicada)
                    var res2 = controller.RegistrarCancelacion(106, 5000m, "Transferencia", "OP-SECOND", "Cancelación 2");
                    var jsonRes2 = Assert.IsType<JsonResult>(res2);
                    bool ok2 = (bool)(ObtenerPropiedad(jsonRes2.Value, "ok") ?? true);

                    return $"ok: {ok2}";
                });

            // Escenario 7: Cancelación válida con saldo real -> aceptada
            runner.Evaluar(
                nombreEscenario: "7. Cancelación legítima: Aceptación con saldo real exacto",
                datoEntrada: "Saldo real DB: S/ 5,000.00 | Monto enviado: S/ 5,000.00",
                esperado: "ok: True, EstadoSolicitud: Pendiente cancelación, PagoRegistrado: 5000.00",
                accion: () =>
                {
                    var options = new DbContextOptionsBuilder<UsuarioContext>()
                        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
                    using var context = new UsuarioContext(options);
                    asegurarCliente(context);
                    prepararSolicitudAprobada(context, 107, 5000m);

                    var controller = CrearLoginController(context);
                    var res = controller.RegistrarCancelacion(107, 5000m, "Transferencia", "OP-LEGIT", "Liquidación voluntaria");
                    var jsonRes = Assert.IsType<JsonResult>(res);
                    bool ok = (bool)(ObtenerPropiedad(jsonRes.Value, "ok") ?? false);

                    var solDb = context.SOLICITUD_CREDITO.First(s => s.Id_Solicitud == 107);
                    var pagoDb = context.PAGO_CANCELACION.First(p => p.SOLICITUD_CREDITO_Id_Solicitud == 107);

                    return $"ok: {ok}, EstadoSolicitud: {solDb.Estado}, PagoRegistrado: {pagoDb.MontoDevuelto:F2}";
                });

            runner.VerificarTodosAprobados();
        }

        [Fact]
        public async Task ProbarF01CancelacionEvaluacionPreservaHistorialYDatosFinancieros()
        {
            var runner = new EscenarioRunner(_output, "F-01: Protección del Historial Financiero en CancelarEvaluacion");

            var options = new DbContextOptionsBuilder<UsuarioContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                .Options;

            using (var context = new UsuarioContext(options))
            {
                var usuario1 = new Usuario
                {
                    Id = 1,
                    Nombre = "Juan",
                    Apellido = "Perez",
                    Dni = "72527818",
                    Celular = "987654321",
                    Correo = "juan@test.com",
                    clave = "hash123",
                    Rol = "Cliente",
                    EstadoActivo = true
                };

                var usuario2 = new Usuario
                {
                    Id = 2,
                    Nombre = "Carlos",
                    Apellido = "Gomez",
                    Dni = "11223344",
                    Celular = "912345678",
                    Correo = "carlos@test.com",
                    clave = "hash456",
                    Rol = "Cliente",
                    EstadoActivo = true
                };

                context.Usuario.AddRange(usuario1, usuario2);

                var solicitud = new SolicitudCredito
                {
                    Id_Solicitud = 301,
                    NumeroSolicitud = "SOL-00301",
                    MontoSolicitado = 10000m,
                    PlazoMeses = 24,
                    InteresEstimado = 15m,
                    FechaSolicitud = DateTime.UtcNow,
                    Estado = "En Evaluación",
                    Usuario_Id_Usuario = 1
                };
                context.SOLICITUD_CREDITO.Add(solicitud);

                var perfil = new PerfilFinanciero
                {
                    Id_PerfilFinanciero = 301,
                    SOLICITUD_CREDITO_Id_Solicitud = 301,
                    IngresoMensual = 4000m,
                    EgresoMensual = 1500m,
                    OtrosCreditos = false,
                    Ocupacion = "Contador",
                    MotivoPrestamo = "Estudios",
                    FechaRegistro = DateTime.UtcNow
                };
                context.PERFIL_FINANCIERO.Add(perfil);

                var cuota = new Cuota
                {
                    Id_Cuota = 301,
                    NumeroCuota = 1,
                    MontoCuota = 500m,
                    Capital = 400m,
                    Interes = 100m,
                    FechaVencimiento = DateTime.UtcNow.AddMonths(1),
                    Estado = "Pendiente",
                    SOLICITUD_CREDITO_Id_Solicitud = 301
                };
                context.CUOTA.Add(cuota);

                var cronograma = new Cronograma
                {
                    Id_Cronograma = 301,
                    CorreoDestino = "juan@test.com",
                    FechaEnvio = DateTime.UtcNow,
                    EstadoEnvio = "Generado",
                    NumeroOperacion = "CRON-00301",
                    SOLICITUD_CREDITO_Id_Solicitud = 301
                };
                context.CRONOGRAMA.Add(cronograma);

                var evaluacion = new Evaluacion_Riesgo
                {
                    Id_Evaluacion = 301,
                    Resultado = "En Revisión",
                    Observacion = "Documentación completa",
                    FechaEvaluacion = DateTime.UtcNow,
                    Responsable = "Analista",
                    SOLICITUD_CREDITO_Id_Solicitud = 301
                };
                context.Evaluacion_Riesgo.Add(evaluacion);

                var historialCred = new HistorialCredito
                {
                    Id_Historial = 301,
                    Banco = "BCP",
                    TipoCredito = "Consumo",
                    Monto = 3000m,
                    PlazoMeses = 12,
                    EstadoCredito = "Pagado",
                    SOLICITUD_CREDITO_Id_Solicitud = 301
                };
                context.HISTORIAL_CREDITO.Add(historialCred);

                var propuesta = new PropuestaCredito
                {
                    Id_Propuesta = 301,
                    SOLICITUD_CREDITO_Id_Solicitud = 301,
                    Monto = 10000m,
                    PlazoMeses = 24,
                    EsRecomendada = true,
                    FechaRegistro = DateTime.UtcNow
                };
                context.PROPUESTA_CREDITO.Add(propuesta);

                var estadoInicial = new HistorialEstado
                {
                    Id_Historial = 301,
                    SOLICITUD_CREDITO_Id_Solicitud = 301,
                    EstadoActual = "En Evaluación",
                    MotivoCambio = "Solicitud enviada a evaluación",
                    FechaCambio = DateTime.UtcNow.AddDays(-1)
                };
                context.HISTORIAL_ESTADO.Add(estadoInicial);

                context.SaveChanges();

                // 1. Anti-IDOR: Usuario 2 no puede cancelar la solicitud de Usuario 1
                var controllerUser2 = CrearLoginController(context);
                var identity = new ClaimsIdentity(new[] { new Claim("Dni", "11223344"), new Claim(ClaimTypes.Role, "Cliente") }, "TestAuth");
                controllerUser2.ControllerContext.HttpContext.User = new ClaimsPrincipal(identity);

                var res1 = await controllerUser2.CancelarEvaluacion(301, "Intento ajeno");
                var jsonRes1 = Assert.IsType<JsonResult>(res1);
                bool ok1 = (bool)(ObtenerPropiedad(jsonRes1.Value, "ok") ?? false);

                runner.Evaluar(
                    nombreEscenario: "1. Anti-IDOR: Rechazo de cancelación si la solicitud pertenece a otro cliente",
                    datoEntrada: "Usuario ID 2 intenta cancelar Solicitud 301 de Usuario 1",
                    esperado: "ok: False",
                    accion: () => $"ok: {ok1}");

                // 2. Validación de motivo obligatorio
                var controller = CrearLoginController(context);
                var res2 = await controller.CancelarEvaluacion(301, "   ");
                var jsonRes2 = Assert.IsType<JsonResult>(res2);
                bool ok2 = (bool)(ObtenerPropiedad(jsonRes2.Value, "ok") ?? false);

                runner.Evaluar(
                    nombreEscenario: "2. Validación de motivo: Rechazo si el motivo es vacío o solo espacios",
                    datoEntrada: "motivo = '   '",
                    esperado: "ok: False",
                    accion: () => $"ok: {ok2}");

                // 3. Cancelación legítima: Conservación absoluta de todas las entidades financieras
                var res3 = await controller.CancelarEvaluacion(301, "Desistimiento voluntario del cliente");
                var jsonRes3 = Assert.IsType<JsonResult>(res3);
                bool ok3 = (bool)(ObtenerPropiedad(jsonRes3.Value, "ok") ?? false);

                var solDb = context.SOLICITUD_CREDITO.FirstOrDefault(s => s.Id_Solicitud == 301);
                bool solExiste = solDb != null;
                string estado = solDb?.Estado ?? "";

                bool perfilExiste = context.PERFIL_FINANCIERO.Any(p => p.SOLICITUD_CREDITO_Id_Solicitud == 301);
                bool cuotasExisten = context.CUOTA.Any(c => c.SOLICITUD_CREDITO_Id_Solicitud == 301);
                bool cronogramaExiste = context.CRONOGRAMA.Any(c => c.SOLICITUD_CREDITO_Id_Solicitud == 301);
                bool evalExiste = context.Evaluacion_Riesgo.Any(e => e.SOLICITUD_CREDITO_Id_Solicitud == 301);
                bool histCredExiste = context.HISTORIAL_CREDITO.Any(h => h.SOLICITUD_CREDITO_Id_Solicitud == 301);

                runner.Evaluar(
                    nombreEscenario: "3. Cancelación legítima: Estado cambia a 'Cancelado' y se conservan todas las entidades",
                    datoEntrada: "Solicitud 301 en evaluación cancelada con motivo válido",
                    esperado: "ok: True, SolicitudExiste: True, Estado: Cancelado, PerfilExiste: True, CuotasExisten: True, CronogramaExiste: True, EvaluacionExiste: True, HistorialCreditoExiste: True",
                    accion: () => $"ok: {ok3}, SolicitudExiste: {solExiste}, Estado: {estado}, PerfilExiste: {perfilExiste}, CuotasExisten: {cuotasExisten}, CronogramaExiste: {cronogramaExiste}, EvaluacionExiste: {evalExiste}, HistorialCreditoExiste: {histCredExiste}");

                // 4. Verificación de auditoría en HISTORIAL_ESTADO y CancelacionEvaluacion
                var histEstado = context.HISTORIAL_ESTADO
                    .Where(h => h.SOLICITUD_CREDITO_Id_Solicitud == 301 && h.EstadoActual == "Cancelado")
                    .OrderByDescending(h => h.FechaCambio)
                    .FirstOrDefault();

                bool histRegistrado = histEstado != null;
                string motivoHistorial = histEstado?.MotivoCambio ?? "";

                var cancEval = context.CancelacionEvaluacion
                    .FirstOrDefault(c => c.IdSolicitud == 301);

                int? cancIdSol = cancEval?.IdSolicitud;
                string responsable = cancEval?.Responsable ?? "";

                runner.Evaluar(
                    nombreEscenario: "4. Auditoría: Registro en HISTORIAL_ESTADO y CancelacionEvaluacion con Responsable 'Cliente'",
                    datoEntrada: "Inspección de HISTORIAL_ESTADO y CancelacionEvaluacion tras cancelación",
                    esperado: "HistorialRegistrado: True, MotivoHistorial: Desistimiento voluntario del cliente, CancelacionIdSolicitud: 301, Responsable: Cliente",
                    accion: () => $"HistorialRegistrado: {histRegistrado}, MotivoHistorial: {motivoHistorial}, CancelacionIdSolicitud: {cancIdSol}, Responsable: {responsable}");

                // 5. Segunda petición: Éxito idempotente y no duplicación de auditoría
                var res5 = await controller.CancelarEvaluacion(301, "Segundo intento repetido");
                var jsonRes5 = Assert.IsType<JsonResult>(res5);
                bool ok5 = (bool)(ObtenerPropiedad(jsonRes5.Value, "ok") ?? false);
                string mensaje5 = (string)(ObtenerPropiedad(jsonRes5.Value, "mensaje") ?? "");

                int totalHistorialCancelado = context.HISTORIAL_ESTADO.Count(h => h.SOLICITUD_CREDITO_Id_Solicitud == 301 && h.EstadoActual == "Cancelado");
                int totalCancelacionEval = context.CancelacionEvaluacion.Count(c => c.IdSolicitud == 301 && c.Responsable == "Cliente");

                runner.Evaluar(
                    nombreEscenario: "5. Idempotencia: Segunda petición devuelve éxito y no duplica registros de auditoría",
                    datoEntrada: "Segunda llamada a CancelarEvaluacion sobre Solicitud 301 (ya cancelada con auditoría)",
                    esperado: "ok: True, TotalHistorial: 1, TotalCancelacion: 1, Mensaje: Tu solicitud fue cancelada correctamente.",
                    accion: () => $"ok: {ok5}, TotalHistorial: {totalHistorialCancelado}, TotalCancelacion: {totalCancelacionEval}, Mensaje: {mensaje5}");

                // 6. Rechazo de cancelación sobre solicitud en estado Aprobado
                var solicitudAprobada = new SolicitudCredito
                {
                    Id_Solicitud = 302,
                    NumeroSolicitud = "SOL-00302",
                    MontoSolicitado = 5000m,
                    PlazoMeses = 12,
                    InteresEstimado = 10m,
                    FechaSolicitud = DateTime.UtcNow,
                    Estado = "Aprobado",
                    Usuario_Id_Usuario = 1
                };
                context.SOLICITUD_CREDITO.Add(solicitudAprobada);
                context.SaveChanges();

                var res6 = await controller.CancelarEvaluacion(302, "Intento sobre aprobada");
                var jsonRes6 = Assert.IsType<JsonResult>(res6);
                bool ok6 = (bool)(ObtenerPropiedad(jsonRes6.Value, "ok") ?? true);

                runner.Evaluar(
                    nombreEscenario: "6. Regla de Negocio: Rechazo de cancelación sobre crédito en estado Aprobado",
                    datoEntrada: "Llamada a CancelarEvaluacion sobre Solicitud 302 (Estado = 'Aprobado')",
                    esperado: "ok: False",
                    accion: () => $"ok: {ok6}");
            }

            runner.VerificarTodosAprobados();
        }

        [Fact]
        public async Task ProbarValidacionDomTamperingRegistrarSolicitudCredito()
        {
            var runner = new EscenarioRunner(_output, "Corrección DOM Tampering en RegistrarSolicitudCredito");

            static UsuarioContext crearContextoAislado()
            {
                var options = new DbContextOptionsBuilder<UsuarioContext>()
                    .UseInMemoryDatabase(Guid.NewGuid().ToString())
                    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                    .Options;
                var context = new UsuarioContext(options);
                context.Usuario.Add(new Usuario
                {
                    Id = 1,
                    Nombre = "Rafael",
                    Apellido = "Rosales",
                    Dni = "72527818",
                    Correo = "cliente.test@gmail.com",
                    Celular = "981999121",
                    Genero = "Masculino",
                    Rol = "Cliente",
                    EstadoActivo = true,
                    clave = "$2a$12$eXampleHashCrediPlus2026SecureBcryptHashValuePadding60"
                });
                context.SaveChanges();
                return context;
            }

            static bool baseDeDatosSinRegistros(UsuarioContext ctx) =>
                !ctx.SOLICITUD_CREDITO.Any() &&
                !ctx.PERFIL_FINANCIERO.Any() &&
                !ctx.METODO_PAGO_SOLICITUD.Any() &&
                !ctx.HISTORIAL_ESTADO.Any();

            static bool solicitudRegistradaCompleta(UsuarioContext ctx, decimal montoEsperado, int plazoEsperado)
            {
                var sol = ctx.SOLICITUD_CREDITO.FirstOrDefault(s => s.Usuario_Id_Usuario == 1);
                if (sol == null) return false;

                bool datosSolicitudOk =
                    sol.MontoSolicitado == montoEsperado &&
                    sol.PlazoMeses == plazoEsperado &&
                    sol.InteresEstimado == 10m &&
                    sol.Estado == "Pendiente";

                bool perfilOk = ctx.PERFIL_FINANCIERO.Any(p => p.SOLICITUD_CREDITO_Id_Solicitud == sol.Id_Solicitud);
                bool metodoOk = ctx.METODO_PAGO_SOLICITUD.Any(m => m.SOLICITUD_CREDITO_Id_Solicitud == sol.Id_Solicitud);
                bool historialOk = ctx.HISTORIAL_ESTADO.Any(h => h.SOLICITUD_CREDITO_Id_Solicitud == sol.Id_Solicitud && h.EstadoActual == "Pendiente");

                return datosSolicitudOk && perfilOk && metodoOk && historialOk;
            }

            // 1. Montos válidos permitidos: S/ 1,000, S/ 1,500, S/ 15,000, S/ 50,000
            decimal[] montosPermitidos = new[] { 1000m, 1500m, 15000m, 50000m };
            foreach (decimal monto in montosPermitidos)
            {
                await runner.EvaluarAsync(
                    nombreEscenario: $"Monto válido permitido: S/ {monto:N0}",
                    datoEntrada: $"Monto: {monto}, Plazo: 24, motivoOtro: null",
                    esperado: "Permitido: True, RegistroCompleto: True, Interes: 10, Confirmacion: true",
                    accionAsync: async () =>
                    {
                        using var context = crearContextoAislado();
                        var controller = CrearLoginController(context);

                        var res = await controller.RegistrarSolicitudCredito(
                            montoSolicitado: monto,
                            plazoMeses: 24,
                            ingresoMensual: 4500m,
                            egresoMensual: 1200m,
                            tieneOtrosCreditos: "No",
                            motivoOtro: null,
                            ocupacion: "Ingeniero",
                            motivoPrestamo: "Negocio",
                            metodoPago: "Transferencia bancaria",
                            entidadPago: "BCP",
                            numeroCuentaPago: "19112345678012",
                            titularCuenta: "Rafael Rosales"
                        );

                        var redirect = Assert.IsType<RedirectToActionResult>(res);
                        bool permitido = redirect.ActionName == "SolicitarCredito" && controller.TempData["Mensaje"] == null;
                        bool registroCompleto = solicitudRegistradaCompleta(context, monto, 24);
                        var sol = context.SOLICITUD_CREDITO.FirstOrDefault();
                        string? confirmacion = controller.TempData["MostrarConfirmacion"]?.ToString();

                        return $"Permitido: {permitido}, RegistroCompleto: {registroCompleto}, Interes: {sol?.InteresEstimado ?? 0m:0}, Confirmacion: {confirmacion}";
                    });
            }

            // 2. Montos inválidos rechazados: S/ 500, S/ 1,250, S/ 15,001, S/ 15,000.50, S/ 49,999, S/ 50,500, S/ 100,000 y negativos
            decimal[] montosRechazados = new[] { 500m, 1250m, 15001m, 15000.50m, 49999m, 50500m, 100000m, -1000m, -500m };
            foreach (decimal monto in montosRechazados)
            {
                await runner.EvaluarAsync(
                    nombreEscenario: $"Monto manipulado rechazado: S/ {monto}",
                    datoEntrada: $"Monto: {monto}, Plazo: 24",
                    esperado: "Rechazado: True, SinRegistrosBD: True, SinConfirmacion: True",
                    accionAsync: async () =>
                    {
                        using var context = crearContextoAislado();
                        var controller = CrearLoginController(context);

                        var res = await controller.RegistrarSolicitudCredito(
                            montoSolicitado: monto,
                            plazoMeses: 24,
                            ingresoMensual: 4500m,
                            egresoMensual: 1200m,
                            tieneOtrosCreditos: "No",
                            motivoOtro: null,
                            ocupacion: "Ingeniero",
                            motivoPrestamo: "Negocio",
                            metodoPago: "Transferencia bancaria",
                            entidadPago: "BCP",
                            numeroCuentaPago: "19112345678012",
                            titularCuenta: "Rafael Rosales"
                        );

                        var redirect = Assert.IsType<RedirectToActionResult>(res);
                        bool rechazado = redirect.ActionName == "SolicitarCredito" && controller.TempData["Mensaje"] != null;
                        bool sinRegistros = baseDeDatosSinRegistros(context);
                        bool sinConfirmacion = controller.TempData["MostrarConfirmacion"] == null;

                        return $"Rechazado: {rechazado}, SinRegistrosBD: {sinRegistros}, SinConfirmacion: {sinConfirmacion}";
                    });
            }

            // 3. Montos vacíos o no numéricos (fallo de enlace/ModelState en el navegador)
            var entradasInvalidasMonto = new (string Etiqueta, string ValorCrudo, string ErrorModelo)[]
            {
                ("Monto vacío", "", "A value is required."),
                ("Monto no numérico", "abc", "The value 'abc' is not valid for montoSolicitado.")
            };

            foreach (var (etiqueta, valorCrudo, errorModelo) in entradasInvalidasMonto)
            {
                await runner.EvaluarAsync(
                    nombreEscenario: $"{etiqueta} rechazado por ModelState",
                    datoEntrada: $"montoSolicitado='{valorCrudo}'",
                    esperado: "Rechazado: True, SinRegistrosBD: True, SinConfirmacion: True",
                    accionAsync: async () =>
                    {
                        using var context = crearContextoAislado();
                        var controller = CrearLoginController(context);
                        controller.ModelState.AddModelError("montoSolicitado", errorModelo);

                        var res = await controller.RegistrarSolicitudCredito(
                            montoSolicitado: 0m,
                            plazoMeses: 24,
                            ingresoMensual: 4500m,
                            egresoMensual: 1200m,
                            tieneOtrosCreditos: "No",
                            motivoOtro: null,
                            ocupacion: "Ingeniero",
                            motivoPrestamo: "Negocio",
                            metodoPago: "Transferencia bancaria",
                            entidadPago: "BCP",
                            numeroCuentaPago: "19112345678012",
                            titularCuenta: "Rafael Rosales"
                        );

                        var redirect = Assert.IsType<RedirectToActionResult>(res);
                        bool rechazado = redirect.ActionName == "SolicitarCredito" && controller.TempData["Mensaje"] != null;
                        bool sinRegistros = baseDeDatosSinRegistros(context);
                        bool sinConfirmacion = controller.TempData["MostrarConfirmacion"] == null;

                        return $"Rechazado: {rechazado}, SinRegistrosBD: {sinRegistros}, SinConfirmacion: {sinConfirmacion}";
                    });
            }

            // 4. Plazos no autorizados rechazados (lista blanca: 12, 18, 24, 30, 36, 48, 60, 72)
            int[] plazosNoPermitidos = new[] { 0, -12, 6, 10, 15, 84 };
            foreach (int plazo in plazosNoPermitidos)
            {
                await runner.EvaluarAsync(
                    nombreEscenario: $"Plazo no autorizado rechazado: {plazo} meses",
                    datoEntrada: $"Monto: 15000, Plazo: {plazo}",
                    esperado: "Rechazado: True, SinRegistrosBD: True, SinConfirmacion: True",
                    accionAsync: async () =>
                    {
                        using var context = crearContextoAislado();
                        var controller = CrearLoginController(context);

                        var res = await controller.RegistrarSolicitudCredito(
                            montoSolicitado: 15000m,
                            plazoMeses: plazo,
                            ingresoMensual: 4500m,
                            egresoMensual: 1200m,
                            tieneOtrosCreditos: "No",
                            motivoOtro: null,
                            ocupacion: "Ingeniero",
                            motivoPrestamo: "Negocio",
                            metodoPago: "Transferencia bancaria",
                            entidadPago: "BCP",
                            numeroCuentaPago: "19112345678012",
                            titularCuenta: "Rafael Rosales"
                        );

                        var redirect = Assert.IsType<RedirectToActionResult>(res);
                        bool rechazado = redirect.ActionName == "SolicitarCredito" && controller.TempData["Mensaje"] != null;
                        bool sinRegistros = baseDeDatosSinRegistros(context);
                        bool sinConfirmacion = controller.TempData["MostrarConfirmacion"] == null;

                        return $"Rechazado: {rechazado}, SinRegistrosBD: {sinRegistros}, SinConfirmacion: {sinConfirmacion}";
                    });
            }

            // 5. Manipulación del interés desde el navegador no altera el 10% establecido por el servidor
            await runner.EvaluarAsync(
                nombreEscenario: "Manipulación del interés desde Form/DOM no altera el 10% del servidor",
                datoEntrada: "Form con InteresEstimado=1, interesEstimado=0, interes=25 | Monto: 15000, Plazo: 36",
                esperado: "Guardado: True, InteresServidor: 10.00",
                accionAsync: async () =>
                {
                    using var context = crearContextoAislado();
                    var controller = CrearLoginController(context);
                    controller.HttpContext.Request.ContentType = "application/x-www-form-urlencoded";
                    controller.HttpContext.Request.Form = new FormCollection(
                        new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
                        {
                            { "InteresEstimado", "1" },
                            { "interesEstimado", "0" },
                            { "interes", "25" }
                        });

                    var res = await controller.RegistrarSolicitudCredito(
                        montoSolicitado: 15000m,
                        plazoMeses: 36,
                        ingresoMensual: 5000m,
                        egresoMensual: 1500m,
                        tieneOtrosCreditos: "No",
                        motivoOtro: null,
                        ocupacion: "Ingeniero",
                        motivoPrestamo: "Vivienda",
                        metodoPago: "Yape",
                        entidadPago: "Yape",
                        numeroCuentaPago: "981999121",
                        titularCuenta: "Rafael Rosales"
                    );

                    Assert.IsType<RedirectToActionResult>(res);
                    var sol = context.SOLICITUD_CREDITO.FirstOrDefault();
                    bool guardado = solicitudRegistradaCompleta(context, 15000m, 36);
                    return $"Guardado: {guardado}, InteresServidor: {sol?.InteresEstimado ?? 0m:F2}";
                });

            // 6. GET SolicitarCredito no muestra confirmación de éxito cuando existe mensaje de error en TempData
            runner.Evaluar(
                nombreEscenario: "Vista SolicitarCredito no muestra confirmación de éxito cuando hay error de validación",
                datoEntrada: "TempData[\"Mensaje\"] presente tras rechazo del backend",
                esperado: "VistaOk: True, ConfirmacionOculta: True",
                accion: () =>
                {
                    using var context = crearContextoAislado();
                    context.SOLICITUD_CREDITO.Add(new SolicitudCredito
                    {
                        Id_Solicitud = 501,
                        NumeroSolicitud = "0501",
                        MontoSolicitado = 5000m,
                        PlazoMeses = 12,
                        InteresEstimado = 10m,
                        FechaSolicitud = DateTime.UtcNow,
                        Estado = "Pendiente",
                        Usuario_Id_Usuario = 1
                    });
                    context.SaveChanges();

                    var controller = CrearLoginController(context);
                    controller.TempData["Mensaje"] = "El monto solicitado debe ser un monto entero en incrementos de S/ 500.";

                    var res = controller.SolicitarCredito();
                    var view = Assert.IsType<ViewResult>(res);
                    bool confirmacionOculta = controller.ViewBag.MostrarConfirmacion != true;

                    return $"VistaOk: {view != null}, ConfirmacionOculta: {confirmacionOculta}";
                });

            // 7. Listas blancas y compatibilidad en RegistrarSolicitudCredito
            var casosWhitelistRechazados = new (string Nombre, string TieneOtros, string Motivo, string? MotivoOtro, string Metodo, string Entidad, string Cuenta)[]
            {
                ("Créditos activos manipulado", "Talvez", "Negocio", null, "Transferencia bancaria", "BCP", "19112345678012"),
                ("Motivo préstamo manipulado", "No", "Cripto", null, "Transferencia bancaria", "BCP", "19112345678012"),
                ("Motivo Otros excede 60 caracteres", "No", "Otros", new string('A', 61), "Transferencia bancaria", "BCP", "19112345678012"),
                ("Método de pago fuera de lista blanca", "No", "Negocio", null, "PayPal", "BCP", "19112345678012"),
                ("Entidad incompatible con Yape", "No", "Negocio", null, "Yape", "BBVA", "981999121"),
                ("Entidad incompatible con Plin", "No", "Negocio", null, "Plin", "Yape", "981999121"),
                ("Celular Yape inválido (no empieza con 9 o longitud != 9)", "No", "Negocio", null, "Yape", "Yape", "81234567"),
                ("Cuenta bancaria con letras o longitud inválida", "No", "Negocio", null, "Transferencia bancaria", "BCP", "ABC-123")
            };

            foreach (var caso in casosWhitelistRechazados)
            {
                await runner.EvaluarAsync(
                    nombreEscenario: $"Whitelist/Formato rechazado: {caso.Nombre}",
                    datoEntrada: $"Otros={caso.TieneOtros}, Motivo={caso.Motivo}, Metodo={caso.Metodo}, Entidad={caso.Entidad}, Cuenta={caso.Cuenta}",
                    esperado: "Rechazado: True, SinRegistrosBD: True",
                    accionAsync: async () =>
                    {
                        using var context = crearContextoAislado();
                        var controller = CrearLoginController(context);

                        var res = await controller.RegistrarSolicitudCredito(
                            montoSolicitado: 15000m,
                            plazoMeses: 24,
                            ingresoMensual: 4500m,
                            egresoMensual: 1200m,
                            tieneOtrosCreditos: caso.TieneOtros,
                            motivoOtro: caso.MotivoOtro,
                            ocupacion: "Ingeniero",
                            motivoPrestamo: caso.Motivo,
                            metodoPago: caso.Metodo,
                            entidadPago: caso.Entidad,
                            numeroCuentaPago: caso.Cuenta,
                            titularCuenta: "Rafael Rosales"
                        );

                        var redirect = Assert.IsType<RedirectToActionResult>(res);
                        bool rechazado = redirect.ActionName == "SolicitarCredito" && controller.TempData["Mensaje"] != null;
                        bool sinRegistros = baseDeDatosSinRegistros(context);
                        return $"Rechazado: {rechazado}, SinRegistrosBD: {sinRegistros}";
                    });
            }

            runner.VerificarTodosAprobados();
        }
    }
}
