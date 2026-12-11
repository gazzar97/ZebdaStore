import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:material_ui/material_ui.dart' show GlobalMaterialLocalizations;
import 'package:intl/intl.dart' as intl;

import 'app_localizations_ar.dart';

// ignore_for_file: type=lint

/// Callers can lookup localized strings with an instance of AppLocalizations
/// returned by `AppLocalizations.of(context)`.
///
/// Applications need to include `AppLocalizations.delegate()` in their app's
/// `localizationDelegates` list, and the locales they support in the app's
/// `supportedLocales` list. For example:
///
/// ```dart
/// import 'gen/app_localizations.dart';
///
/// return MaterialApp(
///   localizationsDelegates: AppLocalizations.localizationsDelegates,
///   supportedLocales: AppLocalizations.supportedLocales,
///   home: MyApplicationHome(),
/// );
/// ```
///
/// ## Update pubspec.yaml
///
/// Please make sure to update your pubspec.yaml to include the following
/// packages:
///
/// ```yaml
/// dependencies:
///   # Internationalization support.
///   flutter_localizations:
///     sdk: flutter
///   intl: any # Use the pinned version from flutter_localizations
///
///   # Rest of dependencies
/// ```
///
/// ## iOS Applications
///
/// iOS applications define key application metadata, including supported
/// locales, in an Info.plist file that is built into the application bundle.
/// To configure the locales supported by your app, you’ll need to edit this
/// file.
///
/// First, open your project’s ios/Runner.xcworkspace Xcode workspace file.
/// Then, in the Project Navigator, open the Info.plist file under the Runner
/// project’s Runner folder.
///
/// Next, select the Information Property List item, select Add Item from the
/// Editor menu, then select Localizations from the pop-up menu.
///
/// Select and expand the newly-created Localizations item then, for each
/// locale your application supports, add a new item and select the locale
/// you wish to add from the pop-up menu in the Value field. This list should
/// be consistent with the languages listed in the AppLocalizations.supportedLocales
/// property.
abstract class AppLocalizations {
  AppLocalizations(String locale)
    : localeName = intl.Intl.canonicalizedLocale(locale.toString());

  final String localeName;

  static AppLocalizations of(BuildContext context) {
    return Localizations.of<AppLocalizations>(context, AppLocalizations)!;
  }

  static const LocalizationsDelegate<AppLocalizations> delegate =
      _AppLocalizationsDelegate();

  /// A list of this localizations delegate along with the default localizations
  /// delegates.
  ///
  /// Returns a list of localizations delegates containing this delegate along with
  /// GlobalMaterialLocalizations.delegates.
  ///
  /// Additional delegates can be added by appending to this list in
  /// MaterialApp. This list does not have to be used at all if a custom list
  /// of delegates is preferred or required.
  static const List<LocalizationsDelegate<dynamic>> localizationsDelegates =
      <LocalizationsDelegate<dynamic>>[
        delegate,
        ...GlobalMaterialLocalizations.delegates,
      ];

  /// A list of this localizations delegate's supported locales.
  static const List<Locale> supportedLocales = <Locale>[Locale('ar')];

  /// App name, used as the window/task title.
  ///
  /// In ar, this message translates to:
  /// **'زبدة'**
  String get appTitle;

  /// App bar title of the server status shell screen.
  ///
  /// In ar, this message translates to:
  /// **'حالة الخادم'**
  String get serverStatusTitle;

  /// Shown while GET /api/v1/ping is in flight.
  ///
  /// In ar, this message translates to:
  /// **'جارٍ التحقق من الاتصال بالخادم…'**
  String get serverStatusChecking;

  /// Shown when the API answered the ping.
  ///
  /// In ar, this message translates to:
  /// **'الخادم يعمل'**
  String get serverStatusUp;

  /// Shown when the ping failed.
  ///
  /// In ar, this message translates to:
  /// **'تعذّر الاتصال بالخادم'**
  String get serverStatusDown;

  /// Generic retry button label.
  ///
  /// In ar, this message translates to:
  /// **'إعادة المحاولة'**
  String get retry;

  /// Message for connection errors and timeouts (NetworkFailure).
  ///
  /// In ar, this message translates to:
  /// **'تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'**
  String get errorNetwork;

  /// Message for any error without a server Problem Details title.
  ///
  /// In ar, this message translates to:
  /// **'حدث خطأ غير متوقع'**
  String get errorUnexpected;

  /// Placeholder text for the group-order invite deep link /g/:code.
  ///
  /// In ar, this message translates to:
  /// **'دعوة للانضمام إلى طلب جماعي: {code}'**
  String joinPlaceholder(String code);

  /// Shown for unknown routes.
  ///
  /// In ar, this message translates to:
  /// **'الصفحة غير موجودة'**
  String get notFound;

  /// Button that navigates back to the home route.
  ///
  /// In ar, this message translates to:
  /// **'العودة إلى الرئيسية'**
  String get backHome;

  /// Semantic label of progress indicators (splash, lists, forms).
  ///
  /// In ar, this message translates to:
  /// **'جارٍ التحميل…'**
  String get loading;

  /// Button that closes an information dialog.
  ///
  /// In ar, this message translates to:
  /// **'حسناً'**
  String get ok;

  /// Button that dismisses a confirmation dialog without acting.
  ///
  /// In ar, this message translates to:
  /// **'إلغاء'**
  String get cancel;

  /// Save button of the profile (M22) and address (M23) forms.
  ///
  /// In ar, this message translates to:
  /// **'حفظ'**
  String get save;

  /// Helper text under optional form fields.
  ///
  /// In ar, this message translates to:
  /// **'اختياري'**
  String get optionalField;

  /// App bar title of the phone entry screen (M02).
  ///
  /// In ar, this message translates to:
  /// **'تسجيل الدخول'**
  String get phoneTitle;

  /// Headline above the phone field on M02.
  ///
  /// In ar, this message translates to:
  /// **'أدخل رقم موبايلك وهنبعتلك رمز تحقق'**
  String get phoneHeadline;

  /// Label of the phone number field (M02) and of the read-only phone on M22.
  ///
  /// In ar, this message translates to:
  /// **'رقم الموبايل'**
  String get phoneFieldLabel;

  /// Hint inside the phone field on M02 (Egyptian mobile format, shown LTR).
  ///
  /// In ar, this message translates to:
  /// **'01xxxxxxxxx'**
  String get phoneFieldHint;

  /// M02 button that calls POST /auth/otp/request.
  ///
  /// In ar, this message translates to:
  /// **'إرسال الرمز'**
  String get phoneSendCode;

  /// Consent sentence under the M02 button (no link until P7.7).
  ///
  /// In ar, this message translates to:
  /// **'بالمتابعة، أنت توافق على الشروط والأحكام وسياسة الخصوصية'**
  String get phoneConsent;

  /// App bar title of the OTP screen (M03) and label of its code field.
  ///
  /// In ar, this message translates to:
  /// **'رمز التحقق'**
  String get otpTitle;

  /// M03 instructions; maskedPhone is the server-masked number, wrapped in an LTR isolate by the app.
  ///
  /// In ar, this message translates to:
  /// **'أدخل الرمز المكون من 6 أرقام المرسل إلى {maskedPhone}'**
  String otpInstructions(String maskedPhone);

  /// M03 button that calls POST /auth/otp/verify.
  ///
  /// In ar, this message translates to:
  /// **'تأكيد'**
  String get otpConfirm;

  /// M03 resend countdown (seconds left before a new code can be requested).
  ///
  /// In ar, this message translates to:
  /// **'إعادة الإرسال بعد {seconds} ث'**
  String otpResendIn(int seconds);

  /// M03 button that requests a new code once the countdown ended.
  ///
  /// In ar, this message translates to:
  /// **'إعادة إرسال الرمز'**
  String get otpResend;

  /// Snackbar after a successful resend on M03.
  ///
  /// In ar, this message translates to:
  /// **'تم إرسال رمز جديد'**
  String get otpResent;

  /// M03 button that goes back to the phone entry screen.
  ///
  /// In ar, this message translates to:
  /// **'تغيير الرقم'**
  String get otpChangeNumber;

  /// M03 fallback when it is opened without a pending OTP challenge.
  ///
  /// In ar, this message translates to:
  /// **'أدخل رقم موبايلك أولاً لنرسل لك رمز التحقق'**
  String get otpNoChallenge;

  /// App bar title of the complete-profile screen (M04).
  ///
  /// In ar, this message translates to:
  /// **'أكمل بياناتك'**
  String get completeProfileTitle;

  /// Intro text on M04.
  ///
  /// In ar, this message translates to:
  /// **'اكتب اسمك عشان نكمل حسابك'**
  String get completeProfileIntro;

  /// Label of the full name field (M04, M22).
  ///
  /// In ar, this message translates to:
  /// **'الاسم بالكامل'**
  String get fullNameLabel;

  /// Label of the optional email field (M04, M22).
  ///
  /// In ar, this message translates to:
  /// **'البريد الإلكتروني'**
  String get emailLabel;

  /// M04 button that saves the profile (PUT /me).
  ///
  /// In ar, this message translates to:
  /// **'متابعة'**
  String get continueAction;

  /// Home placeholder greeting with the customer's name.
  ///
  /// In ar, this message translates to:
  /// **'مرحباً، {name}'**
  String homeGreeting(String name);

  /// Home placeholder greeting when no name is known.
  ///
  /// In ar, this message translates to:
  /// **'مرحباً'**
  String get homeGreetingNoName;

  /// Home button and app bar title of the account screen (M22).
  ///
  /// In ar, this message translates to:
  /// **'حسابي'**
  String get myAccount;

  /// Snackbar after the profile was saved on M22.
  ///
  /// In ar, this message translates to:
  /// **'تم حفظ بياناتك'**
  String get profileSaved;

  /// M22 link and app bar title of the address list (M23).
  ///
  /// In ar, this message translates to:
  /// **'عناويني'**
  String get myAddresses;

  /// M22 logout button, its dialog title and confirm button.
  ///
  /// In ar, this message translates to:
  /// **'تسجيل الخروج'**
  String get logout;

  /// Body of the logout confirmation dialog.
  ///
  /// In ar, this message translates to:
  /// **'هل تريد تسجيل الخروج من هذا الجهاز؟'**
  String get logoutConfirmMessage;

  /// M22 delete-account button, its dialog title and confirm button.
  ///
  /// In ar, this message translates to:
  /// **'حذف الحساب'**
  String get deleteAccount;

  /// Body of the delete-account confirmation dialog (D-033 grace period).
  ///
  /// In ar, this message translates to:
  /// **'الحساب يتوقف فوراً ويتم حذف بياناتك نهائياً بعد 30 يوماً، ويمكنك إلغاء الحذف بتسجيل الدخول خلال هذه المدة.'**
  String get deleteAccountConfirmMessage;

  /// Empty state of the address list (M23).
  ///
  /// In ar, this message translates to:
  /// **'لا توجد عناوين محفوظة بعد'**
  String get addressesEmpty;

  /// M23 button that opens the new-address form.
  ///
  /// In ar, this message translates to:
  /// **'إضافة عنوان'**
  String get addAddress;

  /// Badge on the default address in the M23 list.
  ///
  /// In ar, this message translates to:
  /// **'الافتراضي'**
  String get defaultAddressBadge;

  /// One-line address summary in the M23 list.
  ///
  /// In ar, this message translates to:
  /// **'{street}، {cityArea}، {governorate}'**
  String addressSummary(String street, String cityArea, String governorate);

  /// Tooltip/semantic label of the per-address actions menu (M23).
  ///
  /// In ar, this message translates to:
  /// **'خيارات العنوان'**
  String get addressActions;

  /// M23 action that opens the address form for editing.
  ///
  /// In ar, this message translates to:
  /// **'تعديل'**
  String get editAddress;

  /// M23 action that makes an address the default (PUT isDefault: true).
  ///
  /// In ar, this message translates to:
  /// **'اجعله العنوان الافتراضي'**
  String get setDefaultAddress;

  /// M23 delete action, its dialog title and confirm button.
  ///
  /// In ar, this message translates to:
  /// **'حذف العنوان'**
  String get deleteAddress;

  /// Body of the delete-address confirmation dialog.
  ///
  /// In ar, this message translates to:
  /// **'هل تريد حذف العنوان «{label}»؟'**
  String deleteAddressConfirmMessage(String label);

  /// App bar title of the address form when adding.
  ///
  /// In ar, this message translates to:
  /// **'عنوان جديد'**
  String get addressFormNewTitle;

  /// App bar title of the address form when editing.
  ///
  /// In ar, this message translates to:
  /// **'تعديل العنوان'**
  String get addressFormEditTitle;

  /// Address form: label field (e.g. home, work).
  ///
  /// In ar, this message translates to:
  /// **'اسم العنوان'**
  String get addressLabelLabel;

  /// Suggestion chip for the address label.
  ///
  /// In ar, this message translates to:
  /// **'البيت'**
  String get addressLabelHome;

  /// Suggestion chip for the address label.
  ///
  /// In ar, this message translates to:
  /// **'الشغل'**
  String get addressLabelWork;

  /// Address form: governorate field.
  ///
  /// In ar, this message translates to:
  /// **'المحافظة'**
  String get governorateLabel;

  /// Address form: city/area field.
  ///
  /// In ar, this message translates to:
  /// **'المنطقة'**
  String get cityAreaLabel;

  /// Address form: street field.
  ///
  /// In ar, this message translates to:
  /// **'الشارع'**
  String get streetLabel;

  /// Address form: building field (optional).
  ///
  /// In ar, this message translates to:
  /// **'رقم العمارة'**
  String get buildingLabel;

  /// Address form: floor field (optional).
  ///
  /// In ar, this message translates to:
  /// **'الدور'**
  String get floorLabel;

  /// Address form: apartment field (optional).
  ///
  /// In ar, this message translates to:
  /// **'رقم الشقة'**
  String get apartmentLabel;

  /// Address form: landmark field (optional).
  ///
  /// In ar, this message translates to:
  /// **'علامة مميزة'**
  String get landmarkLabel;

  /// Address form switch that requests this address as the default.
  ///
  /// In ar, this message translates to:
  /// **'عنوان افتراضي'**
  String get defaultAddressSwitch;

  /// Address form opened for an id that is not in the customer's list.
  ///
  /// In ar, this message translates to:
  /// **'العنوان غير موجود'**
  String get addressNotFound;
}

class _AppLocalizationsDelegate
    extends LocalizationsDelegate<AppLocalizations> {
  const _AppLocalizationsDelegate();

  @override
  Future<AppLocalizations> load(Locale locale) {
    return SynchronousFuture<AppLocalizations>(lookupAppLocalizations(locale));
  }

  @override
  bool isSupported(Locale locale) =>
      <String>['ar'].contains(locale.languageCode);

  @override
  bool shouldReload(_AppLocalizationsDelegate old) => false;
}

AppLocalizations lookupAppLocalizations(Locale locale) {
  // Lookup logic when only language code is specified.
  switch (locale.languageCode) {
    case 'ar':
      return AppLocalizationsAr();
  }

  throw FlutterError(
    'AppLocalizations.delegate failed to load unsupported locale "$locale". This is likely '
    'an issue with the localizations generation tool. Please file an issue '
    'on GitHub with a reproducible sample app and the gen-l10n configuration '
    'that was used.',
  );
}
