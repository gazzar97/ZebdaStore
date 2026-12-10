// ignore: unused_import
import 'package:intl/intl.dart' as intl;

import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for Arabic (`ar`).
class AppLocalizationsAr extends AppLocalizations {
  AppLocalizationsAr([String locale = 'ar']) : super(locale);

  @override
  String get appTitle => 'زبدة';

  @override
  String get serverStatusTitle => 'حالة الخادم';

  @override
  String get serverStatusChecking => 'جارٍ التحقق من الاتصال بالخادم…';

  @override
  String get serverStatusUp => 'الخادم يعمل';

  @override
  String get serverStatusDown => 'تعذّر الاتصال بالخادم';

  @override
  String get retry => 'إعادة المحاولة';

  @override
  String get errorNetwork => 'تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى';

  @override
  String get errorUnexpected => 'حدث خطأ غير متوقع';

  @override
  String joinPlaceholder(String code) {
    return 'دعوة للانضمام إلى طلب جماعي: $code';
  }

  @override
  String get notFound => 'الصفحة غير موجودة';

  @override
  String get backHome => 'العودة إلى الرئيسية';
}
