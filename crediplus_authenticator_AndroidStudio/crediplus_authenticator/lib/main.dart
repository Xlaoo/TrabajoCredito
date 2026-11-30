import 'dart:async';
import 'dart:convert';
import 'package:http/http.dart' as http;
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:otp/otp.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'qr_scanner_page.dart';
import 'package:flutter_overlay_window/flutter_overlay_window.dart';
import 'solicitud_login_page.dart';
import 'package:flutter/services.dart';
@pragma('vm:entry-point')
Future<void> _firebaseMessagingBackgroundHandler(
    RemoteMessage message,
    ) async {
  await Firebase.initializeApp();

  debugPrint(
    'Notificación recibida en segundo plano: ${message.messageId}',
  );
}
@pragma('vm:entry-point')
void overlayMain() {
  runApp(
    const MaterialApp(
      debugShowCheckedModeBanner: false,
      home: SolicitudLoginOverlay(
        numeroVerificacion: '',
        solicitudId: '',
      ),
    ),
  );
}
Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();

  await Firebase.initializeApp();

  FirebaseMessaging.onBackgroundMessage(
    _firebaseMessagingBackgroundHandler,
  );

  runApp(const CrediPlusAuthenticatorApp());
}

class CrediPlusAuthenticatorApp extends StatelessWidget {
  const CrediPlusAuthenticatorApp({super.key});

  @override
  Widget build(BuildContext context) {
    const primary = Color(0xFF0F4C81);
    const accent = Color(0xFF2F80ED);

    return MaterialApp(
      debugShowCheckedModeBanner: false,
      title: 'CrediPlus Authenticator',
      theme: ThemeData(
        useMaterial3: true,
        scaffoldBackgroundColor: const Color(0xFFF5F7FA),
        colorScheme: ColorScheme.fromSeed(
          seedColor: primary,
          primary: primary,
          secondary: accent,
          brightness: Brightness.light,
        ),
      ),
      home: const AuthenticatorPage(),
    );
  }
}
class CuentaTotp {
  final String cuenta;
  final String secret;

  const CuentaTotp({
    required this.cuenta,
    required this.secret,
  });

  Map<String, dynamic> toJson() {
    return {
      'cuenta': cuenta,
      'secret': secret,
    };
  }

  factory CuentaTotp.fromJson(
      Map<String, dynamic> json,
      ) {
    return CuentaTotp(
      cuenta: json['cuenta']?.toString() ?? '',
      secret: json['secret']?.toString() ?? '',
    );
  }
}
class AuthenticatorPage extends StatefulWidget {
  const AuthenticatorPage({super.key});

  @override
  State<AuthenticatorPage> createState() =>
      _AuthenticatorPageState();
}

class _AuthenticatorPageState
    extends State<AuthenticatorPage> {
  int? _indiceEliminando;
  static const MethodChannel _channel =
  MethodChannel('crediplus/app_control');

  Future<void> _mandarAplicacionAlFondo() async {
    try {
      await _channel.invokeMethod('moveTaskToBack');
    } catch (e) {
      debugPrint('Error enviando app al fondo: $e');
    }
  }
  Future<void> _configurarNotificaciones() async {
    try {
      final FirebaseMessaging messaging =
          FirebaseMessaging.instance;

      try {
        final NotificationSettings settings =
            await messaging.requestPermission(
          alert: true,
          badge: true,
          sound: true,
        ).timeout(const Duration(seconds: 3));

        debugPrint(
          'Permiso de notificaciones: ${settings.authorizationStatus}',
        );
      } catch (e) {
        debugPrint(
          'Aviso: no se pudo obtener respuesta del permiso de notificaciones: $e',
        );
      }

      // 1. Recuperar token previo de almacenamiento seguro para disponibilidad inmediata
      if (_fcmToken.trim().isEmpty) {
        try {
          final tokenCached = await _secureStorage.read(key: _fcmTokenStorageKey);
          if (tokenCached != null && tokenCached.trim().isNotEmpty) {
            _fcmToken = tokenCached.trim();
            debugPrint('FCM Token recuperado de almacenamiento seguro.');
          }
        } catch (_) {}
      }

      try {
        final String? token = await messaging
            .getToken()
            .timeout(const Duration(seconds: 8));

        if (token != null &&
            token.trim().isNotEmpty) {
          _fcmToken = token.trim();

          debugPrint(
            'FCM TOKEN OBTENIDO: ${_fcmToken.length > 10 ? "${_fcmToken.substring(0, 6)}...${_fcmToken.substring(_fcmToken.length - 4)}" : "***"}',
          );

          await _secureStorage.write(
            key: _fcmTokenStorageKey,
            value: _fcmToken,
          );
        }
      } catch (e) {
        debugPrint(
          'Aviso: no se pudo obtener FCM Token actualizado de Firebase: $e',
        );
      }
    } catch (e) {
      debugPrint(
        'Aviso general en _configurarNotificaciones: $e',
      );
    }
  }
  Future<void> _configurarPermisoFlotante() async {

    final bool tienePermiso =
    await FlutterOverlayWindow.isPermissionGranted();

    if (!tienePermiso) {

      if (!mounted) return;

      final bool? aceptar =
      await showDialog<bool>(
        context: context,
        barrierDismissible: false,
        builder: (context) {
          return AlertDialog(
            title: const Text(
              'Permitir ventana flotante',
            ),
            content: const Text(
              'CrediPlus necesita permiso para mostrar las solicitudes '
                  'de inicio de sesión sobre otras aplicaciones.',
            ),
            actions: [
              TextButton(
                onPressed: () {
                  Navigator.pop(
                    context,
                    false,
                  );
                },
                child: const Text(
                  'AHORA NO',
                ),
              ),
              FilledButton(
                onPressed: () {
                  Navigator.pop(
                    context,
                    true,
                  );
                },
                child: const Text(
                  'PERMITIR',
                ),
              ),
            ],
          );
        },
      );

      if (aceptar == true) {
        await FlutterOverlayWindow.requestPermission();
      }
    }
  }
  StreamSubscription<String>? _tokenRefreshSubscription;

  void _escucharNotificaciones() {
    // Sincronización en segundo plano cuando Firebase emite o actualiza el token FCM
    try {
      _tokenRefreshSubscription =
          FirebaseMessaging.instance.onTokenRefresh.listen((nuevoToken) async {
        if (nuevoToken.trim().isNotEmpty) {
          final tokenLimpio = nuevoToken.trim();
          _fcmToken = tokenLimpio;
          await _secureStorage.write(
            key: _fcmTokenStorageKey,
            value: tokenLimpio,
          );
          debugPrint(
            'FCM onTokenRefresh: Token obtenido y persistido. Sincronizando con backend...',
          );

          // Si ya hay una cuenta vinculada, actualizar el backend de forma asíncrona y no bloqueante
          if (_secretTotp.trim().isNotEmpty && _nombreCuenta.trim().isNotEmpty) {
            _registrarDispositivoBackend().then((res) {
              debugPrint(
                'Sincronización diferida FCM con backend: ${res.mensaje}',
              );
            }).catchError((err) {
              debugPrint(
                'Aviso sincronización diferida FCM: $err',
              );
            });
          }
        }
      });
    } catch (e) {
      debugPrint('Aviso suscribiendo a onTokenRefresh: $e');
    }

    FirebaseMessaging.onMessageOpenedApp.listen(
          (RemoteMessage message) async {
        await _abrirOverlaySolicitud();

        await Future.delayed(
          const Duration(milliseconds: 300),
        );

        await _mandarAplicacionAlFondo();
      },
    );

    FirebaseMessaging.instance
        .getInitialMessage()
        .then((RemoteMessage? message) async {
      if (message != null) {
        await _abrirOverlaySolicitud();

        await Future.delayed(
          const Duration(milliseconds: 300),
        );

        await _mandarAplicacionAlFondo();
      }
    });
  }
  Future<void> _abrirOverlaySolicitud() async {
    bool permiso =
    await FlutterOverlayWindow.isPermissionGranted();

    if (!permiso) {
      final resultado =
      await FlutterOverlayWindow.requestPermission();

      permiso = resultado ?? false;
    }

    if (!permiso) {
      debugPrint(
        'No se concedió permiso para mostrar sobre otras aplicaciones',
      );
      return;
    }

    await FlutterOverlayWindow.showOverlay(
      height: WindowSize.fullCover,
      width: WindowSize.fullCover,
      alignment: OverlayAlignment.center,
      flag: OverlayFlag.focusPointer,
      enableDrag: false,
      overlayTitle: 'CrediPlus Authenticator',
      overlayContent: 'Solicitud de inicio de sesión',
    );
  }

  Timer? _timer;

  final FlutterSecureStorage _secureStorage =
  const FlutterSecureStorage();

  static const String _secretStorageKey =
      'crediplus_totp_secret';

  static const String _accountStorageKey =
      'crediplus_totp_account';

  // Almacenamiento de todas las cuentas y del FCM Token en almacenamiento seguro
  static const String _accountsStorageKey =
      'crediplus_totp_accounts_v2';
  static const String _fcmTokenStorageKey =
      'crediplus_fcm_token_cached';

  final List<CuentaTotp> _cuentas = [];

  int _indiceCuentaSeleccionada = -1;

  int _segundosRestantes = 30;

  String _codigoTotp = '--- ---';

  String _secretTotp = '';

  String _nombreCuenta = '';

  String _fcmToken = '';

  bool _cargando = true;
  String? _errorAlmacenamiento;
  /// URL oficial de producción en Northflank
  static const String _urlProduccion =
      'https://p01--trabajocredito--bg88tvjkmfhg.code.run';

  /// URL de desarrollo local por defecto
  static const String _urlLocalPorDefecto = 'http://192.168.18.13:5280';

  /// Permite sobrescribir el entorno mediante --dart-define=ENTORNO=local o --dart-define=ENTORNO=prod
  static const String _entornoConfigurado =
      String.fromEnvironment('ENTORNO', defaultValue: '');

  /// Permite especificar una URL de backend personalizada mediante --dart-define=BACKEND_URL=http://...
  static const String _backendUrlConfigurado =
      String.fromEnvironment('BACKEND_URL', defaultValue: '');

  /// Determina si la app debe usar el backend local.
  /// En modo Release (kReleaseMode), SIEMPRE usa producción salvo que se especifique
  /// explícitamente ENTORNO=local mediante --dart-define para pruebas deliberadas.
  /// En modo Debug / Profile, puede usar local por defecto para facilitar el desarrollo.
  static bool get _usarBackendLocal {
    if (_entornoConfigurado == 'prod') {
      return false;
    }
    if (_entornoConfigurado == 'local') {
      return true;
    }
    // En modo Release, por seguridad estricta, siempre usa producción por defecto.
    if (kReleaseMode) {
      return false;
    }
    // En modo Debug / desarrollo, usa local por defecto.
    return true;
  }

  /// URL base calculada de forma segura para las peticiones HTTP
  String get _backendBaseUrl {
    if (_backendUrlConfigurado.trim().isNotEmpty) {
      return _backendUrlConfigurado.trim().replaceAll(RegExp(r'/+$'), '');
    }

    if (_usarBackendLocal) {
      return _urlLocalPorDefecto;
    }

    return _urlProduccion;
  }
  bool get _tieneCuenta =>
      _secretTotp.trim().isNotEmpty;

  @override
  void initState() {
    super.initState();

    _inicializarAuthenticator();

    WidgetsBinding.instance.addPostFrameCallback(
          (_) {
        _configurarPermisoFlotante();
      },
    );

    _escucharNotificaciones();

    _timer = Timer.periodic(
      const Duration(seconds: 1),
          (_) => _actualizarTiempo(),
    );
  }

  Future<void> _inicializarAuthenticator() async {
    // 1. CARGA INMEDIATA: Cargar cuentas TOTP guardadas localmente.
    // Se ejecuta antes de cualquier operación de red o Firebase
    // para que la app cargue de inmediato incluso sin conexión a Internet.
    try {
      await _cargarDatosGuardados();
    } catch (e) {
      debugPrint(
        'Error inesperado en _cargarDatosGuardados(): $e',
      );
    } finally {
      if (mounted && _cargando) {
        setState(() {
          _cargando = false;
        });
      }
    }

    if (!mounted) return;

    // Calcular de inmediato el código TOTP con la cuenta seleccionada
    _actualizarTiempo();

    // 2. OPERACIONES REMOTAS EN SEGUNDO PLANO:
    // Configurar notificaciones y registrar dispositivo si hay conexión.
    // No bloquean la interfaz ni la generación de códigos locales.
    try {
      await _configurarNotificaciones();

      if (!mounted) return;

      if (_secretTotp.trim().isNotEmpty) {
        debugPrint(
          'CUENTA GUARDADA: [$_nombreCuenta]',
        );

        final resultado =
            await _registrarDispositivoBackend();

        debugPrint(
          resultado.exitoso
              ? 'DISPOSITIVO VINCULADO AUTOMÁTICAMENTE: ${resultado.mensaje}'
              : 'AVISO VINCULACIÓN AUTOMÁTICA: ${resultado.mensaje}',
        );
      }
    } catch (e) {
      debugPrint(
        'Aviso en inicialización remota (Firebase/Backend): $e',
      );
    }
  }

  Future<void> _cargarDatosGuardados() async {
    try {
      _cuentas.clear();

      // ==========================================
      // 1. INTENTAR CARGAR EL NUEVO FORMATO
      // ==========================================

      final cuentasJson =
      await _secureStorage.read(
        key: _accountsStorageKey,
      );

      if (cuentasJson != null &&
          cuentasJson.trim().isNotEmpty) {
        final List<dynamic> lista =
        jsonDecode(cuentasJson);

        for (final item in lista) {
          final cuenta = CuentaTotp.fromJson(
            Map<String, dynamic>.from(item),
          );

          if (cuenta.secret.trim().isNotEmpty) {
            _cuentas.add(cuenta);
          }
        }
      }

      // ==========================================
      // 2. MIGRAR CUENTA ANTIGUA
      // ==========================================

      if (_cuentas.isEmpty) {
        final secretGuardado =
        await _secureStorage.read(
          key: _secretStorageKey,
        );

        final cuentaGuardada =
        await _secureStorage.read(
          key: _accountStorageKey,
        );

        if (secretGuardado != null &&
            secretGuardado.trim().isNotEmpty) {
          _cuentas.add(
            CuentaTotp(
              cuenta:
              cuentaGuardada?.trim().isNotEmpty ==
                  true
                  ? cuentaGuardada!.trim()
                  : 'Cuenta principal',
              secret: secretGuardado.trim(),
            ),
          );

          await _guardarListaCuentas();

          debugPrint(
            'Cuenta anterior migrada al sistema multicuenta',
          );
        }
      }

      // ==========================================
      // 3. SELECCIONAR PRIMERA CUENTA
      // ==========================================

      if (_cuentas.isNotEmpty) {
        _indiceCuentaSeleccionada = 0;

        _secretTotp =
            _cuentas[0].secret;

        _nombreCuenta =
            _cuentas[0].cuenta;
      } else {
        _indiceCuentaSeleccionada = -1;
        _secretTotp = '';
        _nombreCuenta = '';
      }

      if (!mounted) return;

      setState(() {
        _cargando = false;
        _errorAlmacenamiento = null;
      });

      debugPrint(
        'CUENTAS TOTP CARGADAS: ${_cuentas.length}',
      );
    } catch (e) {
      debugPrint(
        'Error cargando cuentas TOTP: $e',
      );

      if (!mounted) return;

      setState(() {
        _cargando = false;
        _errorAlmacenamiento =
            'Error al acceder al almacenamiento seguro ($e). Tus cuentas no han sido borradas. Toca "Reintentar lectura" o reinicia la app.';
      });
    } finally {
      if (mounted && _cargando) {
        setState(() {
          _cargando = false;
        });
      }
    }
  }

  Future<void> _guardarListaCuentas() async {
    final lista =
    _cuentas
        .map((cuenta) => cuenta.toJson())
        .toList();

    await _secureStorage.write(
      key: _accountsStorageKey,
      value: jsonEncode(lista),
    );

    debugPrint(
      'Lista de cuentas guardada: ${_cuentas.length}',
    );
  }

  Future<void> _guardarCuenta({
    required String secret,
    required String cuenta,
  }) async {
    final secretLimpio =
    secret.trim().replaceAll(' ', '').toUpperCase();

    final cuentaLimpia =
    cuenta.trim().isEmpty
        ? 'Cuenta principal'
        : cuenta.trim();

    // Evitar duplicar exactamente la misma cuenta.
    final indiceExistente =
    _cuentas.indexWhere(
          (x) =>
      x.cuenta.toLowerCase() ==
          cuentaLimpia.toLowerCase() &&
          x.secret == secretLimpio,
    );

    if (indiceExistente >= 0) {
      _indiceCuentaSeleccionada =
          indiceExistente;

      await _seleccionarCuenta(
        indiceExistente,
      );

      return;
    }

    _cuentas.add(
      CuentaTotp(
        cuenta: cuentaLimpia,
        secret: secretLimpio,
      ),
    );

    _indiceCuentaSeleccionada =
        _cuentas.length - 1;

    await _guardarListaCuentas();

    debugPrint(
      'Nueva cuenta agregada. Total: ${_cuentas.length}',
    );
  }

  void _actualizarTiempo() {
    if (!mounted) return;

    if (_secretTotp.isEmpty) {
      if (_codigoTotp != '--- ---') {
        setState(() {
          _codigoTotp = '--- ---';
          _segundosRestantes = 30;
        });
      }

      return;
    }

    try {
      final ahora =
          DateTime.now().millisecondsSinceEpoch;

      final segundosActuales =
          ahora ~/ 1000;

      final codigo =
      OTP.generateTOTPCodeString(
        _secretTotp,
        ahora,
        interval: 30,
        length: 6,
        algorithm: Algorithm.SHA1,
        isGoogle: true,
      );

      if (!mounted) return;

      setState(() {
        _segundosRestantes =
            30 - (segundosActuales % 30);

        _codigoTotp =
        '${codigo.substring(0, 3)} '
            '${codigo.substring(3, 6)}';
      });
    } catch (e) {
      debugPrint(
        'Error generando código TOTP: $e',
      );

      if (!mounted) return;

      setState(() {
        _codigoTotp = '--- ---';
      });
    }
  }

  String _obtenerCuentaDesdeQr(Uri uri) {
    String cuenta = '';

    try {
      final ruta =
      Uri.decodeComponent(uri.path);

      if (ruta.isNotEmpty) {
        final rutaLimpia =
        ruta.startsWith('/')
            ? ruta.substring(1)
            : ruta;

        if (rutaLimpia.contains(':')) {
          cuenta =
              rutaLimpia
                  .split(':')
                  .skip(1)
                  .join(':')
                  .trim();
        } else {
          cuenta = rutaLimpia.trim();
        }
      }
    } catch (_) {}

    if (cuenta.isEmpty) {
      cuenta = 'Cuenta principal';
    }

    return cuenta;
  }

  Future<void> _configurarCuenta({
    required String secret,
    required String cuenta,
  }) async {
    final secretLimpio = secret
        .trim()
        .replaceAll(' ', '')
        .toUpperCase();

    if (secretLimpio.isEmpty) {
      throw const FormatException(
        'La clave secreta está vacía',
      );
    }

    // Probamos el secreto antes de guardarlo.
    OTP.generateTOTPCodeString(
      secretLimpio,
      DateTime.now().millisecondsSinceEpoch,
      interval: 30,
      length: 6,
      algorithm: Algorithm.SHA1,
      isGoogle: true,
    );

    final cuentaLimpia =
    cuenta.trim().isEmpty
        ? 'Cuenta principal'
        : cuenta.trim();

    await _guardarCuenta(
      secret: secretLimpio,
      cuenta: cuentaLimpia,
    );

    if (!mounted) return;

    await _seleccionarCuenta(
      _indiceCuentaSeleccionada,
    );
  }
  Future<({bool exitoso, String mensaje})> _registrarDispositivoBackend() async {
    try {
      if (_nombreCuenta.trim().isEmpty) {
        debugPrint(
          'No existe correo para registrar el dispositivo.',
        );
        return (exitoso: false, mensaje: 'No hay un correo asociado a la cuenta.');
      }

      if (_secretTotp.trim().isEmpty) {
        debugPrint(
          'No existe secreto TOTP.',
        );
        return (exitoso: false, mensaje: 'No se encontró la clave secreta TOTP.');
      }

      // 1. Obtener FCM Token de forma resiliente y no bloqueante
      String token = _fcmToken.trim();
      bool tokenFcmDisponible = false;

      // Si el token en memoria está vacío, intentar recuperarlo de Secure Storage
      if (token.isEmpty) {
        try {
          final tokenCached = await _secureStorage.read(key: _fcmTokenStorageKey);
          if (tokenCached != null && tokenCached.trim().isNotEmpty) {
            token = tokenCached.trim();
            _fcmToken = token;
            tokenFcmDisponible = true;
          }
        } catch (_) {}
      } else {
        tokenFcmDisponible = true;
      }

      // Si aún sigue vacío, solicitarlo a Firebase clasificando detalladamente cualquier excepción
      if (token.isEmpty) {
        try {
          final nuevoToken = await FirebaseMessaging.instance
              .getToken()
              .timeout(const Duration(seconds: 8));

          if (nuevoToken != null && nuevoToken.trim().isNotEmpty) {
            token = nuevoToken.trim();
            _fcmToken = token;
            tokenFcmDisponible = true;
            await _secureStorage.write(
              key: _fcmTokenStorageKey,
              value: token,
            );
            debugPrint('FCM Token obtenido exitosamente de FirebaseMessaging.');
          } else {
            debugPrint(
              'Aviso diagnóstico FCM: FirebaseMessaging.getToken() retornó null o vacío. Posible falta de conectividad o Google Play Services no sincronizado.',
            );
          }
        } on FirebaseException catch (fe) {
          debugPrint(
            'Aviso diagnóstico FCM (FirebaseException): [code: ${fe.code}] ${fe.message}',
          );
        } on TimeoutException catch (te) {
          debugPrint(
            'Aviso diagnóstico FCM (TimeoutException 8s): $te',
          );
        } catch (e) {
          debugPrint(
            'Aviso diagnóstico FCM (${e.runtimeType}): $e',
          );
        }
      }

      // Si después de los intentos el token FCM no está disponible, NO bloquear la vinculación TOTP.
      // Se continúa con cadena vacía para que el backend valide el código TOTP y complete la vinculación.
      if (!tokenFcmDisponible || token.isEmpty) {
        debugPrint(
          'Vinculación TOTP continúa sin FCM Token inmediato. Se sincronizará en segundo plano cuando esté disponible.',
        );
      }

      final codigoTotp =
      OTP.generateTOTPCodeString(
        _secretTotp,
        DateTime.now().millisecondsSinceEpoch,
        interval: 30,
        length: 6,
        algorithm: Algorithm.SHA1,
        isGoogle: true,
      );

      final urlRegistro = Uri.parse(
        '$_backendBaseUrl/Login/RegistrarDispositivoAuthenticator',
      );

      http.Response? respuesta;
      dynamic errorCapturado;

      // Intentar hasta 2 veces con timeout de 10 segundos para mayor tolerancia en redes móviles
      for (int intento = 1; intento <= 2; intento++) {
        try {
          debugPrint('Conectando con backend CrediPlus (intento $intento/2)...');
          respuesta = await http.post(
            urlRegistro,
            headers: {
              'Content-Type': 'application/x-www-form-urlencoded',
            },
            body: {
              'correo': _nombreCuenta.trim(),
              'codigoTotp': codigoTotp,
              'fcmToken': token,
              'nombreDispositivo': 'Android',
            },
          ).timeout(const Duration(seconds: 10));

          if (respuesta.statusCode == 200) {
            break;
          }
        } catch (e) {
          errorCapturado = e;
          debugPrint('Intento $intento falló: $e');
          if (intento < 2) {
            await Future.delayed(const Duration(milliseconds: 600));
          }
        }
      }

      if (respuesta == null) {
        debugPrint('ERROR CONECTANDO AL BACKEND: $errorCapturado');
        return (
          exitoso: false,
          mensaje: 'No fue posible conectar con el servidor CrediPlus ($errorCapturado). Verifica tu acceso a internet.'
        );
      }

      debugPrint(
        'HTTP REGISTRO DISPOSITIVO: ${respuesta.statusCode}',
      );

      debugPrint(
        'RESPUESTA REGISTRO: ${respuesta.body}',
      );

      if (respuesta.statusCode != 200) {
        debugPrint(
          'HTTP ${respuesta.statusCode}: ${respuesta.body}',
        );
        return (
          exitoso: false,
          mensaje: 'El servidor respondió con código HTTP ${respuesta.statusCode}.'
        );
      }

      final datos = jsonDecode(respuesta.body);

      if (datos['ok'] != true) {
        final mensajeError = datos['mensaje']?.toString() ??
            'El servidor rechazó el registro del dispositivo.';
        debugPrint(mensajeError);
        return (exitoso: false, mensaje: mensajeError);
      }

      return (
        exitoso: true,
        mensaje: datos['mensaje']?.toString() ?? 'Dispositivo vinculado correctamente.'
      );
    } catch (e) {
      debugPrint(
        'ERROR REGISTRANDO DISPOSITIVO: $e',
      );

      return (
        exitoso: false,
        mensaje: 'Error inesperado durante la vinculación: $e'
      );
    }
  }
  Future<void> _seleccionarCuenta(
      int indice,
      ) async {
    if (indice < 0 ||
        indice >= _cuentas.length) {
      return;
    }

    final cuenta =
    _cuentas[indice];

    if (!mounted) return;

    setState(() {
      _indiceCuentaSeleccionada =
          indice;

      _secretTotp =
          cuenta.secret;

      _nombreCuenta =
          cuenta.cuenta;

      _codigoTotp =
      '--- ---';
    });

    _actualizarTiempo();

    debugPrint(
      'CUENTA SELECCIONADA: ${cuenta.cuenta}',
    );
  }
  Future<void> _eliminarCuenta(int indice) async {
    if (_indiceEliminando != null) {
      return;
    }
    if (indice < 0 || indice >= _cuentas.length) {
      return;
    }

    final cuentaEliminar = _cuentas[indice];

    // ==========================================
    // CONFIRMAR
    // ==========================================

    final confirmar = await showDialog<bool>(
      context: context,
      builder: (context) {
        return AlertDialog(
          title: const Text(
            'Eliminar cuenta',
          ),
          content: Text(
            '¿Deseas eliminar ${cuentaEliminar.cuenta} '
                'de CrediPlus Authenticator?\n\n'
                'La cuenta tendrá que configurarse nuevamente '
                'si deseas volver a utilizar Authenticator.',
          ),
          actions: [
            TextButton(
              onPressed: () =>
                  Navigator.pop(context, false),
              child: const Text(
                'Cancelar',
              ),
            ),
            TextButton(
              onPressed: () =>
                  Navigator.pop(context, true),
              child: const Text(
                'Eliminar',
                style: TextStyle(
                  color: Colors.red,
                  fontWeight: FontWeight.bold,
                ),
              ),
            ),
          ],
        );
      },
    );

    if (confirmar != true) {
      return;
    }
    if (!mounted) return;

    setState(() {
      _indiceEliminando = indice;
    });
    // ==========================================
    // PROCESO DE DESVINCULACIÓN REMOTA Y LOCAL
    // ==========================================

    bool desvinculacionRemotaExitosa = false;
    bool cuentaInexistenteEnServidor = false;
    String mensajeServidor = '';

    try {
      String token = _fcmToken.trim();

      if (token.isEmpty) {
        try {
          final tokenCached = await _secureStorage.read(key: _fcmTokenStorageKey);
          if (tokenCached != null && tokenCached.trim().isNotEmpty) {
            token = tokenCached.trim();
            _fcmToken = token;
          }
        } catch (_) {}
      }

      if (token.isEmpty) {
        try {
          final nuevoToken =
          await FirebaseMessaging.instance.getToken().timeout(const Duration(seconds: 4));

          if (nuevoToken != null && nuevoToken.trim().isNotEmpty) {
            token = nuevoToken.trim();
            _fcmToken = token;
          }
        } catch (_) {}
      }

      // Si aún no hay token FCM, usamos un identificador local seguro para completar la solicitud
      if (token.isEmpty) {
        token = 'offline-device-local';
      }

      // ==========================================
      // GENERAR TOTP DE LA CUENTA QUE SE ELIMINARÁ
      // ==========================================

      final codigoTotp =
      OTP.generateTOTPCodeString(
        cuentaEliminar.secret,
        DateTime.now().millisecondsSinceEpoch,
        interval: 30,
        length: 6,
        algorithm: Algorithm.SHA1,
        isGoogle: true,
      );

      // ==========================================
      // PEDIR AL SERVIDOR LA DESVINCULACIÓN
      // ==========================================

      try {
        final respuesta =
        await http.post(
          Uri.parse(
            '$_backendBaseUrl/Login/EliminarCuentaAuthenticator',
          ),
          headers: {
            'Content-Type':
            'application/x-www-form-urlencoded',
          },
          body: {
            'correo':
            cuentaEliminar.cuenta.trim(),
            'codigoTotp':
            codigoTotp,
            'fcmToken':
            token,
          },
        ).timeout(const Duration(seconds: 8));

        debugPrint(
          'HTTP ELIMINAR AUTHENTICATOR: ${respuesta.statusCode}',
        );

        debugPrint(
          'RESPUESTA ELIMINAR AUTHENTICATOR: ${respuesta.body}',
        );

        if (respuesta.statusCode == 200) {
          final datos = jsonDecode(respuesta.body);
          if (datos['ok'] == true) {
            desvinculacionRemotaExitosa = true;
            cuentaInexistenteEnServidor = datos['yaEliminado'] == true;
            mensajeServidor = datos['mensaje']?.toString() ?? '';
          } else {
            // El servidor respondió con un rechazo explícito de validación
            final msg = datos['mensaje']?.toString() ?? 'Rechazo del servidor';
            // Si el servidor indica que la cuenta no existe o no tiene authenticator,
            // permitimos la limpieza local sin marcar error bloqueante.
            final msgLower = msg.toLowerCase();
            if (msgLower.contains('no se encontró') ||
                msgLower.contains('no existe') ||
                msgLower.contains('no tiene authenticator')) {
              cuentaInexistenteEnServidor = true;
              desvinculacionRemotaExitosa = true;
              mensajeServidor = msg;
            } else {
              throw Exception(msg);
            }
          }
        } else if (respuesta.statusCode == 404) {
          // El recurso no existe en el servidor
          cuentaInexistenteEnServidor = true;
          desvinculacionRemotaExitosa = true;
          mensajeServidor = 'La cuenta ya no existe en el servidor.';
        } else {
          throw Exception('Error del servidor (HTTP ${respuesta.statusCode}).');
        }
      } catch (errorHttp) {
        // Si hay una excepción que no sea de validación (por ejemplo timeout o sin internet)
        // re-lanzamos para no borrar erróneamente si el usuario esperaba desvinculación remota en línea,
        // o notificamos con precisión al usuario.
        rethrow;
      }

      // ==========================================
      // ELIMINAR DE ALMACENAMIENTO LOCAL
      // ==========================================

      _cuentas.removeAt(indice);

      if (_cuentas.isEmpty) {
        _indiceCuentaSeleccionada = -1;

        _secretTotp = '';
        _nombreCuenta = '';
        _codigoTotp = '------';
      } else {
        if (_indiceCuentaSeleccionada == indice) {
          _indiceCuentaSeleccionada = 0;
        } else if (_indiceCuentaSeleccionada > indice) {
          _indiceCuentaSeleccionada--;
        }

        if (_indiceCuentaSeleccionada < 0) {
          _indiceCuentaSeleccionada = 0;
        }

        if (_indiceCuentaSeleccionada >=
            _cuentas.length) {
          _indiceCuentaSeleccionada =
              _cuentas.length - 1;
        }

        final nuevaCuenta =
        _cuentas[
        _indiceCuentaSeleccionada];

        _secretTotp =
            nuevaCuenta.secret;

        _nombreCuenta =
            nuevaCuenta.cuenta;

        _codigoTotp =
        '--- ---';

        _actualizarTiempo();
      }

      await _guardarListaCuentas();

      if (!mounted) return;

      setState(() {});

      final mensajeFinal = cuentaInexistenteEnServidor
          ? 'Cuenta eliminada localmente (no existía vinculación activa en el servidor).'
          : (mensajeServidor.isNotEmpty
              ? mensajeServidor
              : 'Cuenta eliminada y Authenticator desvinculado correctamente.');

      debugPrint(
        'Desvinculación completada con éxito. Remoto: $desvinculacionRemotaExitosa, Inexistente: $cuentaInexistenteEnServidor, Detalle: $mensajeServidor',
      );

      ScaffoldMessenger.of(context)
          .showSnackBar(
        SnackBar(
          content: Text(mensajeFinal),
          behavior: SnackBarBehavior.floating,
          backgroundColor: const Color(0xFF0F4C81),
        ),
      );
    } catch (e) {
      debugPrint(
        'ERROR ELIMINANDO CUENTA: $e',
      );

      if (mounted) {
        // En caso de fallo de conexión u otro error en el servidor,
        // informamos con claridad y permitimos una acción opcional de forzar eliminación local si el usuario lo desea.
        ScaffoldMessenger.of(context)
            .showSnackBar(
          SnackBar(
            content: Text(
              'No se pudo desvincular en el servidor: $e',
            ),
            backgroundColor: Colors.red,
            behavior: SnackBarBehavior.floating,
            duration: const Duration(seconds: 6),
            action: SnackBarAction(
              label: 'Borrar solo local',
              textColor: Colors.white,
              onPressed: () async {
                if (indice >= 0 && indice < _cuentas.length) {
                  setState(() {
                    _cuentas.removeAt(indice);
                    if (_cuentas.isEmpty) {
                      _indiceCuentaSeleccionada = -1;
                      _secretTotp = '';
                      _nombreCuenta = '';
                      _codigoTotp = '------';
                    } else {
                      _indiceCuentaSeleccionada = 0;
                      final c = _cuentas[0];
                      _secretTotp = c.secret;
                      _nombreCuenta = c.cuenta;
                      _codigoTotp = '--- ---';
                      _actualizarTiempo();
                    }
                  });
                  await _guardarListaCuentas();
                  if (mounted) {
                    ScaffoldMessenger.of(context).showSnackBar(
                      const SnackBar(
                        content: Text('Cuenta eliminada únicamente del almacenamiento local.'),
                        behavior: SnackBarBehavior.floating,
                      ),
                    );
                  }
                }
              },
            ),
          ),
        );
      }
    } finally {
      if (mounted) {
        setState(() {
          _indiceEliminando = null;
        });
      }
    }
  }
  @override
  void dispose() {
    _timer?.cancel();
    _tokenRefreshSubscription?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final progreso =
    _tieneCuenta
        ? _segundosRestantes / 30
        : 0.0;

    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            _buildHeader(),
            Expanded(
              child: SingleChildScrollView(
                padding:
                const EdgeInsets.fromLTRB(
                  20,
                  24,
                  20,
                  30,
                ),
                child: Column(
                  crossAxisAlignment:
                  CrossAxisAlignment.stretch,
                  children: [
                    _buildWelcome(),
                    const SizedBox(height: 24),
                    if (_errorAlmacenamiento != null) ...[
                      _buildErrorAlmacenamiento(),
                      const SizedBox(height: 16),
                    ],
                    _buildCodeCard(progreso),
                    const SizedBox(height: 22),
                    _buildScanButton(),
                    const SizedBox(height: 12),

                    _buildManualButton(),

                    const SizedBox(height: 24),

                    if (_cuentas.isNotEmpty)
                      _buildListaCuentas(),

                    if (_cuentas.isNotEmpty)
                      const SizedBox(height: 28),

                    _buildSecurityInfo(),
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
      bottomNavigationBar:
      _buildBottomBar(),
    );
  }

  Widget _buildHeader() {
    return Container(
      padding: const EdgeInsets.fromLTRB(
        20,
        18,
        12,
        18,
      ),
      decoration: const BoxDecoration(
        color: Colors.white,
        boxShadow: [
          BoxShadow(
            color: Color(0x0D000000),
            blurRadius: 18,
            offset: Offset(0, 6),
          ),
        ],
      ),
      child: Row(
        children: [
          Container(
            width: 46,
            height: 46,
            decoration: BoxDecoration(
              color: const Color(0xFFEAF2FF),
              borderRadius: BorderRadius.circular(14),
            ),
            child: const Icon(
              Icons.shield_rounded,
              color: Color(0xFF0F4C81),
              size: 28,
            ),
          ),

          const SizedBox(width: 12),

          const Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  'CrediPlus',
                  style: TextStyle(
                    fontSize: 21,
                    fontWeight: FontWeight.w800,
                    color: Color(0xFF101828),
                  ),
                ),
                SizedBox(height: 2),
                Text(
                  'Authenticator',
                  style: TextStyle(
                    fontSize: 14,
                    color: Color(0xFF667085),
                    fontWeight: FontWeight.w500,
                  ),
                ),
              ],
            ),
          ),

          IconButton(
            onPressed: () {},
            icon: const Icon(
              Icons.notifications_none_rounded,
              color: Color(0xFF475467),
            ),
          ),
          IconButton(
            onPressed: () {},
            icon: const Icon(
              Icons.settings_outlined,
              color: Color(0xFF475467),
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildWelcome() {
    return const Column(
      crossAxisAlignment:
      CrossAxisAlignment.start,
      children: [
        Text(
          'Tu acceso seguro',
          style: TextStyle(
            fontSize: 28,
            fontWeight:
            FontWeight.w800,
            color:
            Color(0xFF101828),
          ),
        ),
        SizedBox(height: 8),
        Text(
          'Genera códigos temporales para proteger tus cuentas y accesos.',
          style: TextStyle(
            fontSize: 15,
            height: 1.45,
            color:
            Color(0xFF667085),
          ),
        ),
      ],
    );
  }

  Widget _buildErrorAlmacenamiento() {
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: const Color(0xFFFEF3F2),
        borderRadius: BorderRadius.circular(18),
        border: Border.all(
          color: const Color(0xFFFECDCA),
          width: 1.5,
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Row(
            children: [
              Icon(
                Icons.warning_amber_rounded,
                color: Color(0xFFD92D20),
                size: 22,
              ),
              SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Aviso de almacenamiento seguro',
                  style: TextStyle(
                    fontWeight: FontWeight.w800,
                    color: Color(0xFFB42318),
                    fontSize: 14,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 8),
          Text(
            _errorAlmacenamiento ?? '',
            style: const TextStyle(
              color: Color(0xFF531109),
              fontSize: 13,
              height: 1.4,
            ),
          ),
          const SizedBox(height: 10),
          Align(
            alignment: Alignment.centerRight,
            child: TextButton.icon(
              onPressed: () {
                setState(() {
                  _cargando = true;
                  _errorAlmacenamiento = null;
                });
                _cargarDatosGuardados();
              },
              icon: const Icon(
                Icons.refresh_rounded,
                size: 18,
                color: Color(0xFFB42318),
              ),
              label: const Text(
                'Reintentar lectura',
                style: TextStyle(
                  color: Color(0xFFB42318),
                  fontWeight: FontWeight.w700,
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildCodeCard(
      double progreso,
      ) {
    return Container(
      decoration: BoxDecoration(
        gradient:
        const LinearGradient(
          begin: Alignment.topLeft,
          end:
          Alignment.bottomRight,
          colors: [
            Color(0xFF123E68),
            Color(0xFF1E5F9E),
            Color(0xFF2F80ED),
          ],
        ),
        borderRadius:
        BorderRadius.circular(28),
        boxShadow: const [
          BoxShadow(
            color:
            Color(0x332F80ED),
            blurRadius: 28,
            offset:
            Offset(0, 14),
          ),
        ],
      ),
      padding:
      const EdgeInsets.all(24),
      child: Column(
        children: [
          Row(
            children: [
              Container(
                width: 52,
                height: 52,
                decoration:
                BoxDecoration(
                  color: Colors.white
                      .withOpacity(0.15),
                  borderRadius:
                  BorderRadius.circular(
                    16,
                  ),
                ),
                child: const Icon(
                  Icons
                      .account_balance_wallet_outlined,
                  color: Colors.white,
                  size: 28,
                ),
              ),
              const SizedBox(width: 14),
              Expanded(
                child: Column(
                  crossAxisAlignment:
                  CrossAxisAlignment
                      .start,
                  children: [
                    const Text(
                      'CrediPlus',
                      style: TextStyle(
                        color:
                        Colors.white,
                        fontSize: 20,
                        fontWeight:
                        FontWeight
                            .w800,
                      ),
                    ),
                    const SizedBox(
                      height: 3,
                    ),
                    Text(
                      _cargando
                          ? 'Cargando...'
                          : _errorAlmacenamiento != null
                          ? 'Error al leer almacenamiento'
                          : _tieneCuenta
                          ? (_nombreCuenta
                          .isEmpty
                          ? 'Cuenta principal'
                          : _nombreCuenta)
                          : 'Sin cuenta configurada',
                      style:
                      const TextStyle(
                        color:
                        Color(
                          0xFFD6E7FA,
                        ),
                        fontSize: 14,
                      ),
                    ),
                  ],
                ),
              ),
              Container(
                padding:
                const EdgeInsets
                    .symmetric(
                  horizontal: 10,
                  vertical: 6,
                ),
                decoration:
                BoxDecoration(
                  color: Colors.white
                      .withOpacity(0.14),
                  borderRadius:
                  BorderRadius.circular(
                    20,
                  ),
                ),
                child: Row(
                  children: [
                    Icon(
                      _tieneCuenta
                          ? Icons
                          .verified_user_outlined
                          : Icons
                          .shield_outlined,
                      color: Colors.white,
                      size: 16,
                    ),
                    const SizedBox(
                      width: 5,
                    ),
                    Text(
                      _errorAlmacenamiento != null
                          ? 'Error de lectura'
                          : _tieneCuenta
                          ? 'Protegido'
                          : 'Sin configurar',
                      style:
                      const TextStyle(
                        color:
                        Colors.white,
                        fontSize: 12,
                        fontWeight:
                        FontWeight
                            .w600,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
          const SizedBox(height: 34),
          const Text(
            'CÓDIGO DE VERIFICACIÓN',
            style: TextStyle(
              color:
              Color(0xFFD6E7FA),
              fontSize: 12,
              fontWeight:
              FontWeight.w700,
              letterSpacing: 1.2,
            ),
          ),
          const SizedBox(height: 12),
          Text(
            _cargando
                ? '... ...'
                : _codigoTotp,
            style: const TextStyle(
              color: Colors.white,
              fontSize: 52,
              fontWeight:
              FontWeight.w900,
              letterSpacing: 5,
            ),
          ),
          const SizedBox(height: 24),
          Container(
            padding:
            const EdgeInsets
                .symmetric(
              horizontal: 16,
              vertical: 12,
            ),
            decoration:
            BoxDecoration(
              color: Colors.white
                  .withOpacity(0.12),
              borderRadius:
              BorderRadius.circular(
                16,
              ),
            ),
            child: Row(
              children: [
                SizedBox(
                  width: 34,
                  height: 34,
                  child:
                  CircularProgressIndicator(
                    value:
                    _tieneCuenta
                        ? progreso
                        : 0,
                    strokeWidth: 4,
                    backgroundColor:
                    Colors.white
                        .withOpacity(
                      0.18,
                    ),
                    valueColor:
                    const AlwaysStoppedAnimation<
                        Color>(
                      Colors.white,
                    ),
                  ),
                ),
                const SizedBox(
                  width: 12,
                ),
                Expanded(
                  child: Text(
                    _cargando
                        ? 'Cargando cuenta...'
                        : _errorAlmacenamiento != null
                        ? 'Error de almacenamiento seguro'
                        : _tieneCuenta
                        ? 'Nuevo código en $_segundosRestantes segundos'
                        : 'Agrega una cuenta para comenzar',
                    style:
                    const TextStyle(
                      color:
                      Colors.white,
                      fontSize: 14,
                      fontWeight:
                      FontWeight
                          .w600,
                    ),
                  ),
                ),
                Icon(
                  _tieneCuenta
                      ? Icons
                      .timer_outlined
                      : Icons
                      .add_circle_outline,
                  color: Colors.white,
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildScanButton() {
    return FilledButton.icon(
      onPressed: () async {
        final resultado =
        await Navigator.push<String>(
          context,
          MaterialPageRoute(
            builder: (context) =>
            const QrScannerPage(),
          ),
        );

        if (!mounted) return;

        if (resultado == null ||
            resultado.isEmpty) {
          return;
        }

        debugPrint(
          'QR leído: $resultado',
        );

        try {
          final uri =
          Uri.parse(resultado);

          if (uri.scheme
              .toLowerCase() !=
              'otpauth' ||
              uri.host
                  .toLowerCase() !=
                  'totp') {
            throw const FormatException(
              'El QR no es un código TOTP válido',
            );
          }

          final secret =
          uri.queryParameters[
          'secret'];

          if (secret == null ||
              secret.trim().isEmpty) {
            throw const FormatException(
              'El QR no contiene una clave secreta',
            );
          }

          final cuenta =
          _obtenerCuentaDesdeQr(
            uri,
          );

          await _configurarCuenta(
            secret: secret,
            cuenta: cuenta,
          );

          final resultadoRegistro =
          await _registrarDispositivoBackend();

          if (!mounted) return;

          if (!resultadoRegistro.exitoso) {
            ScaffoldMessenger.of(context).showSnackBar(
              SnackBar(
                content: Text(
                  'La cuenta TOTP se guardó, pero no se pudo vincular este celular: ${resultadoRegistro.mensaje}',
                ),
                behavior: SnackBarBehavior.floating,
                backgroundColor: Colors.red,
                duration: const Duration(seconds: 5),
              ),
            );

            return;
          }

          ScaffoldMessenger.of(context).showSnackBar(
            SnackBar(
              content: Text(
                resultadoRegistro.mensaje.isNotEmpty
                    ? resultadoRegistro.mensaje
                    : 'Authenticator configurado y dispositivo vinculado correctamente',
              ),
              behavior: SnackBarBehavior.floating,
              backgroundColor: const Color(0xFF0F4C81),
            ),
          );
        } catch (e) {
          debugPrint(
            'Error procesando QR: $e',
          );

          if (!mounted) return;

          ScaffoldMessenger.of(
            context,
          ).showSnackBar(
            const SnackBar(
              content: Text(
                'El código QR no es un código TOTP válido',
              ),
              behavior:
              SnackBarBehavior
                  .floating,
              backgroundColor:
              Colors.red,
            ),
          );
        }
      },
      style:
      FilledButton.styleFrom(
        backgroundColor:
        const Color(
          0xFF0F4C81,
        ),
        foregroundColor:
        Colors.white,
        minimumSize:
        const Size.fromHeight(
          58,
        ),
        shape:
        RoundedRectangleBorder(
          borderRadius:
          BorderRadius.circular(
            18,
          ),
        ),
        elevation: 0,
      ),
      icon: const Icon(
        Icons
            .qr_code_scanner_rounded,
        size: 24,
      ),
      label: const Text(
        'Escanear código QR',
        style: TextStyle(
          fontSize: 16,
          fontWeight:
          FontWeight.w700,
        ),
      ),
    );
  }

  Widget _buildManualButton() {
    return OutlinedButton.icon(
      onPressed: () async {
        final cuentaController =
        TextEditingController();

        final secretController =
        TextEditingController();

        final resultado =
        await showDialog<bool>(
          context: context,
          builder: (context) {
            return AlertDialog(
              title: const Text(
                'Agregar cuenta',
                style: TextStyle(
                  fontWeight:
                  FontWeight.w800,
                ),
              ),
              content: Column(
                mainAxisSize:
                MainAxisSize.min,
                children: [
                  TextField(
                    controller:
                    cuentaController,
                    decoration:
                    const InputDecoration(
                      labelText:
                      'Nombre de cuenta',
                      hintText:
                      'Ejemplo: 87654321',
                      border:
                      OutlineInputBorder(),
                    ),
                  ),
                  const SizedBox(
                    height: 16,
                  ),
                  TextField(
                    controller:
                    secretController,
                    autocorrect: false,
                    enableSuggestions:
                    false,
                    textCapitalization:
                    TextCapitalization
                        .characters,
                    decoration:
                    const InputDecoration(
                      labelText:
                      'Clave secreta',
                      hintText:
                      'Ejemplo: NB2W45DFOIZA',
                      border:
                      OutlineInputBorder(),
                    ),
                  ),
                ],
              ),
              actions: [
                TextButton(
                  onPressed: () {
                    Navigator.pop(
                      context,
                      false,
                    );
                  },
                  child: const Text(
                    'CANCELAR',
                  ),
                ),
                FilledButton(
                  onPressed: () {
                    Navigator.pop(
                      context,
                      true,
                    );
                  },
                  child: const Text(
                    'AGREGAR',
                  ),
                ),
              ],
            );
          },
        );

        if (!mounted) return;

        if (resultado != true) {
          return;
        }

        final cuenta =
        cuentaController.text
            .trim();

        final secret =
        secretController.text
            .trim()
            .replaceAll(
          ' ',
          '',
        )
            .toUpperCase();

        if (secret.isEmpty) {
          ScaffoldMessenger.of(
            context,
          ).showSnackBar(
            const SnackBar(
              content: Text(
                'Debes ingresar una clave secreta',
              ),
              behavior:
              SnackBarBehavior
                  .floating,
              backgroundColor:
              Colors.red,
            ),
          );

          return;
        }

        try {
          await _configurarCuenta(
            secret: secret,
            cuenta: cuenta,
          );

          final resultadoRegistro =
          await _registrarDispositivoBackend();

          debugPrint(
            resultadoRegistro.exitoso
                ? 'DISPOSITIVO REGISTRADO CORRECTAMENTE: ${resultadoRegistro.mensaje}'
                : 'NO SE PUDO REGISTRAR EL DISPOSITIVO: ${resultadoRegistro.mensaje}',
          );

          if (!mounted) return;

          ScaffoldMessenger.of(
            context,
          ).showSnackBar(
            SnackBar(
              content: Text(
                resultadoRegistro.exitoso
                    ? 'Cuenta agregada y dispositivo vinculado correctamente'
                    : 'Cuenta agregada localmente (${resultadoRegistro.mensaje})',
              ),
              behavior: SnackBarBehavior.floating,
              backgroundColor: resultadoRegistro.exitoso
                  ? const Color(0xFF0F4C81)
                  : Colors.orange.shade800,
            ),
          );
        } catch (e) {
          debugPrint(
            'Error agregando clave manual: $e',
          );

          if (!mounted) return;

          ScaffoldMessenger.of(
            context,
          ).showSnackBar(
            const SnackBar(
              content: Text(
                'La clave secreta no es válida',
              ),
              behavior:
              SnackBarBehavior
                  .floating,
              backgroundColor:
              Colors.red,
            ),
          );
        }
      },
      style:
      OutlinedButton.styleFrom(
        minimumSize:
        const Size.fromHeight(
          56,
        ),
        side: const BorderSide(
          color:
          Color(
            0xFFD0D5DD,
          ),
        ),
        shape:
        RoundedRectangleBorder(
          borderRadius:
          BorderRadius.circular(
            18,
          ),
        ),
        foregroundColor:
        const Color(
          0xFF344054,
        ),
      ),
      icon: const Icon(
        Icons.key_rounded,
      ),
      label: const Text(
        'Agregar clave manualmente',
        style: TextStyle(
          fontSize: 15,
          fontWeight:
          FontWeight.w700,
        ),
      ),
    );
  }
  Widget _buildListaCuentas() {
    return Column(
      crossAxisAlignment:
      CrossAxisAlignment.start,
      children: [
        const Text(
          'MIS CUENTAS',
          style: TextStyle(
            fontSize: 13,
            fontWeight: FontWeight.w800,
            letterSpacing: 1.1,
            color: Color(0xFF667085),
          ),
        ),

        const SizedBox(height: 12),

        ...List.generate(
          _cuentas.length,
              (index) {
            final cuenta =
            _cuentas[index];

            final seleccionada =
                index ==
                    _indiceCuentaSeleccionada;

            return Padding(
              padding:
              const EdgeInsets.only(
                bottom: 10,
              ),
              child: Material(
                color: Colors.white,
                borderRadius:
                BorderRadius.circular(18),
                child: InkWell(
                  borderRadius:
                  BorderRadius.circular(18),

                  onTap: () async {
                    await _seleccionarCuenta(
                      index,
                    );
                  },

                  child: Container(
                    padding:
                    const EdgeInsets.all(16),

                    decoration: BoxDecoration(
                      borderRadius:
                      BorderRadius.circular(
                        18,
                      ),
                      border: Border.all(
                        color: seleccionada
                            ? const Color(
                          0xFF2F80ED,
                        )
                            : const Color(
                          0xFFE4E7EC,
                        ),
                        width:
                        seleccionada
                            ? 2
                            : 1,
                      ),
                    ),

                    child: Row(
                      children: [
                        Container(
                          width: 44,
                          height: 44,
                          decoration:
                          BoxDecoration(
                            color: seleccionada
                                ? const Color(
                              0xFFEAF2FF,
                            )
                                : const Color(
                              0xFFF2F4F7,
                            ),
                            borderRadius:
                            BorderRadius
                                .circular(
                              13,
                            ),
                          ),
                          child: Icon(
                            Icons
                                .shield_outlined,
                            color: seleccionada
                                ? const Color(
                              0xFF0F4C81,
                            )
                                : const Color(
                              0xFF667085,
                            ),
                          ),
                        ),

                        const SizedBox(
                          width: 13,
                        ),

                        Expanded(
                          child: Column(
                            crossAxisAlignment:
                            CrossAxisAlignment
                                .start,
                            children: [
                              const Text(
                                'CrediPlus',
                                style:
                                TextStyle(
                                  fontSize: 15,
                                  fontWeight:
                                  FontWeight
                                      .w800,
                                  color: Color(
                                    0xFF101828,
                                  ),
                                ),
                              ),

                              const SizedBox(
                                height: 3,
                              ),

                              Text(
                                cuenta.cuenta,
                                overflow:
                                TextOverflow
                                    .ellipsis,
                                style:
                                const TextStyle(
                                  fontSize: 13,
                                  color: Color(
                                    0xFF667085,
                                  ),
                                ),
                              ),
                            ],
                          ),
                        ),

                        Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            if (seleccionada)
                              const Icon(
                                Icons.check_circle_rounded,
                                color: Color(0xFF2F80ED),
                                size: 24,
                              ),

                            if (seleccionada)
                              const SizedBox(width: 6),

                            IconButton(
                              tooltip: _indiceEliminando == index
                                  ? 'Eliminando...'
                                  : 'Eliminar cuenta',

                              onPressed: _indiceEliminando != null
                                  ? null
                                  : () async {
                                await _eliminarCuenta(index);
                              },

                              icon: _indiceEliminando == index
                                  ? const SizedBox(
                                width: 22,
                                height: 22,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2.5,
                                ),
                              )
                                  : const Icon(
                                Icons.delete_outline_rounded,
                                color: Color(0xFFD92D20),
                                size: 24,
                              ),
                            ),
                          ],
                        ),
                      ],
                    ),
                  ),
                ),
              ),
            );
          },
        ),
      ],
    );
  }
  Widget _buildSecurityInfo() {
    return Container(
      padding:
      const EdgeInsets.all(18),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius:
        BorderRadius.circular(20),
        border: Border.all(
          color:
          const Color(
            0xFFE4E7EC,
          ),
        ),
      ),
      child: const Row(
        crossAxisAlignment:
        CrossAxisAlignment.start,
        children: [
          Icon(
            Icons
                .lock_outline_rounded,
            color:
            Color(
              0xFF0F4C81,
            ),
            size: 26,
          ),
          SizedBox(width: 14),
          Expanded(
            child: Column(
              crossAxisAlignment:
              CrossAxisAlignment
                  .start,
              children: [
                Text(
                  'Tus códigos permanecen privados',
                  style:
                  TextStyle(
                    fontWeight:
                    FontWeight
                        .w800,
                    fontSize: 15,
                    color:
                    Color(
                      0xFF101828,
                    ),
                  ),
                ),
                SizedBox(height: 6),
                Text(
                  'Los códigos se generan en tu dispositivo y cambian automáticamente cada 30 segundos.',
                  style:
                  TextStyle(
                    fontSize: 14,
                    height: 1.4,
                    color:
                    Color(
                      0xFF667085,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildBottomBar() {
    return NavigationBar(
      selectedIndex: 0,
      destinations: const [
        NavigationDestination(
          icon:
          Icon(
            Icons.shield_outlined,
          ),
          selectedIcon:
          Icon(
            Icons.shield_rounded,
          ),
          label: 'Códigos',
        ),
        NavigationDestination(
          icon:
          Icon(
            Icons
                .qr_code_2_outlined,
          ),
          label: 'Agregar',
        ),
        NavigationDestination(
          icon:
          Icon(
            Icons.person_outline,
          ),
          label: 'Cuenta',
        ),
      ],
    );
  }
}