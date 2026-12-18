// ignore: unused_import
import 'package:intl/intl.dart' as intl;

import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for Arabic (`ar`).
class AppLocalizationsAr extends AppLocalizations {
  AppLocalizationsAr([String locale = 'ar']) : super(locale);

  @override
  String get appTitle => 'زبدة الهانم';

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
  String get phoneHeadline => 'أدخل رقم موبايلك عشان تسجّل دخولك';

  @override
  String get phoneFieldLabel => 'رقم الموبايل';

  @override
  String get phoneFieldHint => '01xxxxxxxxx';

  @override
  String get phoneContinue => 'متابعة';

  @override
  String get passwordHeadline => 'أدخل كلمة المرور';

  @override
  String get passwordLabel => 'كلمة المرور';

  @override
  String get passwordLoginAction => 'دخول';

  @override
  String get forgotPassword => 'نسيت كلمة المرور؟';

  @override
  String get showPassword => 'إظهار كلمة المرور';

  @override
  String get hidePassword => 'إخفاء كلمة المرور';

  @override
  String get createPasswordTitle => 'اعمل كلمة مرور';

  @override
  String get resetPasswordTitle => 'اعمل كلمة مرور جديدة';

  @override
  String get createPasswordMessage =>
      'هتستخدمها المرة الجاية لما تسجّل دخولك بدل رمز التحقق.';

  @override
  String get newPasswordLabel => 'كلمة المرور الجديدة';

  @override
  String get confirmPasswordLabel => 'تأكيد كلمة المرور';

  @override
  String get passwordHint => '8 حروف أو أرقام على الأقل';

  @override
  String get passwordMismatch => 'كلمة المرور وتأكيدها مش متطابقين';

  @override
  String get savePassword => 'حفظ كلمة المرور';

  @override
  String get passwordSaved => 'تم حفظ كلمة المرور';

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

  @override
  String moneyAmount(String amount) {
    return '$amount ج.م';
  }

  @override
  String get navHome => 'الرئيسية';

  @override
  String get navCategories => 'الأقسام';

  @override
  String get searchHint => 'ابحث عن منتج';

  @override
  String get homeOnSale => 'العروض';

  @override
  String get homeNewest => 'وصل حديثاً';

  @override
  String get seeAll => 'عرض الكل';

  @override
  String seeAllSemantics(String section) {
    return 'عرض كل $section';
  }

  @override
  String get homeEmpty => 'لا توجد منتجات حالياً';

  @override
  String get categoriesEmpty => 'لا توجد أقسام حالياً';

  @override
  String get productsTitle => 'المنتجات';

  @override
  String get allChip => 'الكل';

  @override
  String get sortTooltip => 'ترتيب المنتجات';

  @override
  String get sortNewest => 'الأحدث';

  @override
  String get sortPriceAsc => 'السعر من الأقل';

  @override
  String get sortPriceDesc => 'السعر من الأعلى';

  @override
  String get listingEmpty => 'لا توجد منتجات هنا حالياً';

  @override
  String get loadMoreFailed => 'تعذّر تحميل المزيد من المنتجات';

  @override
  String searchNoResults(String query) {
    return 'لا توجد نتائج لـ \"$query\"';
  }

  @override
  String get searchMinLength => 'اكتب حرفين على الأقل للبحث';

  @override
  String get recentSearches => 'عمليات البحث الأخيرة';

  @override
  String get clearAll => 'مسح الكل';

  @override
  String removeRecentSearch(String query) {
    return 'حذف \"$query\" من عمليات البحث الأخيرة';
  }

  @override
  String get clearSearch => 'مسح نص البحث';

  @override
  String get multipleSizes => 'أحجام متعددة';

  @override
  String get stockAvailable => 'متوفر';

  @override
  String get stockLow => 'كمية محدودة';

  @override
  String get stockOut => 'غير متوفر';

  @override
  String get productUnavailable => 'المنتج غير متاح';

  @override
  String get noImage => 'لا توجد صورة';

  @override
  String productImageOf(int index, int count) {
    return 'صورة $index من $count';
  }

  @override
  String productCardSemantics(String name, String price) {
    return '$name، $price';
  }

  @override
  String priceBefore(String price) {
    return 'بدلاً من $price';
  }

  @override
  String get variantsLabel => 'الحجم';

  @override
  String get descriptionTitle => 'الوصف';

  @override
  String get sortRelevance => 'الأكثر صلة';

  @override
  String semanticsAppend(String text, String extra) {
    return '$text، $extra';
  }

  @override
  String get navCart => 'السلة';

  @override
  String cartBadgeSemantics(int count) {
    String _temp0 = intl.Intl.pluralLogic(
      count,
      locale: localeName,
      other: '$count منتج',
      many: '$count منتجاً',
      few: '$count منتجات',
      two: 'منتجان',
      one: 'منتج واحد',
    );
    return '$_temp0';
  }

  @override
  String get addToCart => 'أضف للسلة';

  @override
  String get addToCartOutOfStock => 'غير متوفر';

  @override
  String get addedToCart => 'تمت الإضافة للسلة';

  @override
  String get viewCart => 'عرض السلة';

  @override
  String get increaseQuantity => 'زيادة الكمية';

  @override
  String get decreaseQuantity => 'تقليل الكمية';

  @override
  String get removeFromCart => 'حذف';

  @override
  String quantityValue(int count) {
    return 'الكمية $count';
  }

  @override
  String lineSubtotalSemantics(String amount) {
    return 'إجمالي المنتج $amount';
  }

  @override
  String get promoCodeLabel => 'كود الخصم';

  @override
  String get applyPromoCode => 'تطبيق';

  @override
  String get removePromoCode => 'إزالة';

  @override
  String promoCodeSemantics(String code, String message) {
    return 'كود الخصم $code، $message';
  }

  @override
  String get cartSubtotal => 'المجموع';

  @override
  String get cartDelivery => 'التوصيل';

  @override
  String get deliveryFree => 'مجاني';

  @override
  String get cartTotal => 'الإجمالي';

  @override
  String freeDeliveryRemaining(String amount) {
    return 'أضف $amount للتوصيل المجاني';
  }

  @override
  String get freeDeliveryReached => 'التوصيل مجاني';

  @override
  String minimumOrderNotice(String amount) {
    return 'الحد الأدنى للطلب $amount';
  }

  @override
  String get cartEmpty => 'سلتك فاضية';

  @override
  String get browseProducts => 'تصفح المنتجات';

  @override
  String get loginPromptTitle => 'سجّل دخولك الأول';

  @override
  String get loginPromptMessage =>
      'سجّل دخولك برقم موبايلك عشان تضيف منتجات للسلة وتطلب.';

  @override
  String get loginAction => 'تسجيل الدخول';

  @override
  String get later => 'لاحقاً';

  @override
  String get accountGuestTitle => 'أهلاً بيك!';

  @override
  String get accountGuestMessage =>
      'سجّل دخولك برقم موبايلك عشان تستخدم السلة وتتابع طلباتك وعناوينك.';
}
