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

  @override
  String get loading => 'جارٍ التحميل…';

  @override
  String get ok => 'حسناً';

  @override
  String get cancel => 'إلغاء';

  @override
  String get save => 'حفظ';

  @override
  String get optionalField => 'اختياري';

  @override
  String get phoneTitle => 'تسجيل الدخول';

  @override
  String get phoneHeadline => 'أدخل رقم موبايلك وهنبعتلك رمز تحقق';

  @override
  String get phoneFieldLabel => 'رقم الموبايل';

  @override
  String get phoneFieldHint => '01xxxxxxxxx';

  @override
  String get phoneSendCode => 'إرسال الرمز';

  @override
  String get phoneConsent =>
      'بالمتابعة، أنت توافق على الشروط والأحكام وسياسة الخصوصية';

  @override
  String get otpTitle => 'رمز التحقق';

  @override
  String otpInstructions(String maskedPhone) {
    return 'أدخل الرمز المكون من 6 أرقام المرسل إلى $maskedPhone';
  }

  @override
  String get otpConfirm => 'تأكيد';

  @override
  String otpResendIn(int seconds) {
    return 'إعادة الإرسال بعد $seconds ث';
  }

  @override
  String get otpResend => 'إعادة إرسال الرمز';

  @override
  String get otpResent => 'تم إرسال رمز جديد';

  @override
  String get otpChangeNumber => 'تغيير الرقم';

  @override
  String get otpNoChallenge => 'أدخل رقم موبايلك أولاً لنرسل لك رمز التحقق';

  @override
  String get completeProfileTitle => 'أكمل بياناتك';

  @override
  String get completeProfileIntro => 'اكتب اسمك عشان نكمل حسابك';

  @override
  String get fullNameLabel => 'الاسم بالكامل';

  @override
  String get emailLabel => 'البريد الإلكتروني';

  @override
  String get continueAction => 'متابعة';

  @override
  String homeGreeting(String name) {
    return 'مرحباً، $name';
  }

  @override
  String get homeGreetingNoName => 'مرحباً';

  @override
  String get myAccount => 'حسابي';

  @override
  String get profileSaved => 'تم حفظ بياناتك';

  @override
  String get myAddresses => 'عناويني';

  @override
  String get logout => 'تسجيل الخروج';

  @override
  String get logoutConfirmMessage => 'هل تريد تسجيل الخروج من هذا الجهاز؟';

  @override
  String get deleteAccount => 'حذف الحساب';

  @override
  String get deleteAccountConfirmMessage =>
      'الحساب يتوقف فوراً ويتم حذف بياناتك نهائياً بعد 30 يوماً، ويمكنك إلغاء الحذف بتسجيل الدخول خلال هذه المدة.';

  @override
  String get addressesEmpty => 'لا توجد عناوين محفوظة بعد';

  @override
  String get addAddress => 'إضافة عنوان';

  @override
  String get defaultAddressBadge => 'الافتراضي';

  @override
  String addressSummary(String street, String cityArea, String governorate) {
    return '$street، $cityArea، $governorate';
  }

  @override
  String get addressActions => 'خيارات العنوان';

  @override
  String get editAddress => 'تعديل';

  @override
  String get setDefaultAddress => 'اجعله العنوان الافتراضي';

  @override
  String get deleteAddress => 'حذف العنوان';

  @override
  String deleteAddressConfirmMessage(String label) {
    return 'هل تريد حذف العنوان «$label»؟';
  }

  @override
  String get addressFormNewTitle => 'عنوان جديد';

  @override
  String get addressFormEditTitle => 'تعديل العنوان';

  @override
  String get addressLabelLabel => 'اسم العنوان';

  @override
  String get addressLabelHome => 'البيت';

  @override
  String get addressLabelWork => 'الشغل';

  @override
  String get governorateLabel => 'المحافظة';

  @override
  String get cityAreaLabel => 'المنطقة';

  @override
  String get streetLabel => 'الشارع';

  @override
  String get buildingLabel => 'رقم العمارة';

  @override
  String get floorLabel => 'الدور';

  @override
  String get apartmentLabel => 'رقم الشقة';

  @override
  String get landmarkLabel => 'علامة مميزة';

  @override
  String get defaultAddressSwitch => 'عنوان افتراضي';

  @override
  String get addressNotFound => 'العنوان غير موجود';
}
