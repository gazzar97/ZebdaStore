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
  /// **'زبدة الهانم'**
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
  /// **'أدخل رقم موبايلك عشان تسجّل دخولك'**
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

  /// M02 button: asks the API which sign-in method the number uses (POST /auth/login/options), then opens M02a (password) or M03 (OTP).
  ///
  /// In ar, this message translates to:
  /// **'متابعة'**
  String get phoneContinue;

  /// Headline of the password sign-in screen (M02a).
  ///
  /// In ar, this message translates to:
  /// **'أدخل كلمة المرور'**
  String get passwordHeadline;

  /// Label of the password field on M02a and app bar title of the create-password screen (M03a).
  ///
  /// In ar, this message translates to:
  /// **'كلمة المرور'**
  String get passwordLabel;

  /// M02a button that signs in with phone + password (POST /auth/password/login).
  ///
  /// In ar, this message translates to:
  /// **'دخول'**
  String get passwordLoginAction;

  /// M02a link: requests an OTP for the same number to reset the password.
  ///
  /// In ar, this message translates to:
  /// **'نسيت كلمة المرور؟'**
  String get forgotPassword;

  /// Tooltip and semantics label of the password visibility toggle while the password is hidden.
  ///
  /// In ar, this message translates to:
  /// **'إظهار كلمة المرور'**
  String get showPassword;

  /// Tooltip and semantics label of the password visibility toggle while the password is visible.
  ///
  /// In ar, this message translates to:
  /// **'إخفاء كلمة المرور'**
  String get hidePassword;

  /// M03a headline after the first OTP sign-in (no password yet).
  ///
  /// In ar, this message translates to:
  /// **'اعمل كلمة مرور'**
  String get createPasswordTitle;

  /// M03a headline in reset mode (after forgot password).
  ///
  /// In ar, this message translates to:
  /// **'اعمل كلمة مرور جديدة'**
  String get resetPasswordTitle;

  /// M03a explanation under the headline.
  ///
  /// In ar, this message translates to:
  /// **'هتستخدمها المرة الجاية لما تسجّل دخولك بدل رمز التحقق.'**
  String get createPasswordMessage;

  /// Label of the new-password field on M03a.
  ///
  /// In ar, this message translates to:
  /// **'كلمة المرور الجديدة'**
  String get newPasswordLabel;

  /// Label of the confirm-password field on M03a.
  ///
  /// In ar, this message translates to:
  /// **'تأكيد كلمة المرور'**
  String get confirmPasswordLabel;

  /// Helper text under the new-password field on M03a (the length rule itself is the API's).
  ///
  /// In ar, this message translates to:
  /// **'8 حروف أو أرقام على الأقل'**
  String get passwordHint;

  /// M03a error when the confirmation differs from the new password (the only client-side check).
  ///
  /// In ar, this message translates to:
  /// **'كلمة المرور وتأكيدها مش متطابقين'**
  String get passwordMismatch;

  /// M03a button that saves the password (PUT /me/password).
  ///
  /// In ar, this message translates to:
  /// **'حفظ كلمة المرور'**
  String get savePassword;

  /// Snackbar after the password was saved on M03a.
  ///
  /// In ar, this message translates to:
  /// **'تم حفظ كلمة المرور'**
  String get passwordSaved;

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

  /// Account tab label (bottom bar) and app bar title of the account screen (M22).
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

  /// Money display (docs/13 §10): formatted amount with two decimals, then the currency.
  ///
  /// In ar, this message translates to:
  /// **'{amount} ج.م'**
  String moneyAmount(String amount);

  /// Bottom bar: Home tab (M05).
  ///
  /// In ar, this message translates to:
  /// **'الرئيسية'**
  String get navHome;

  /// Bottom bar: Categories tab (M08a) and its app bar title.
  ///
  /// In ar, this message translates to:
  /// **'الأقسام'**
  String get navCategories;

  /// Hint of the search field on Home (M05) and Search (M07).
  ///
  /// In ar, this message translates to:
  /// **'ابحث عن منتج'**
  String get searchHint;

  /// Home section and listing title for products on sale.
  ///
  /// In ar, this message translates to:
  /// **'العروض'**
  String get homeOnSale;

  /// Home section and listing title for the newest products.
  ///
  /// In ar, this message translates to:
  /// **'وصل حديثاً'**
  String get homeNewest;

  /// Link at the end of a home section header that opens the full listing.
  ///
  /// In ar, this message translates to:
  /// **'عرض الكل'**
  String get seeAll;

  /// Semantic label of the «see all» link of a home section.
  ///
  /// In ar, this message translates to:
  /// **'عرض كل {section}'**
  String seeAllSemantics(String section);

  /// Home empty state when the catalog has no categories and no products.
  ///
  /// In ar, this message translates to:
  /// **'لا توجد منتجات حالياً'**
  String get homeEmpty;

  /// Categories tab (M08a) empty state.
  ///
  /// In ar, this message translates to:
  /// **'لا توجد أقسام حالياً'**
  String get categoriesEmpty;

  /// Generic product listing title (M06).
  ///
  /// In ar, this message translates to:
  /// **'المنتجات'**
  String get productsTitle;

  /// First sub-category chip on a category listing: all products of the category.
  ///
  /// In ar, this message translates to:
  /// **'الكل'**
  String get allChip;

  /// Tooltip/semantic label of the sort menu button on M06.
  ///
  /// In ar, this message translates to:
  /// **'ترتيب المنتجات'**
  String get sortTooltip;

  /// Sort option: newest first.
  ///
  /// In ar, this message translates to:
  /// **'الأحدث'**
  String get sortNewest;

  /// Sort option: price ascending.
  ///
  /// In ar, this message translates to:
  /// **'السعر من الأقل'**
  String get sortPriceAsc;

  /// Sort option: price descending.
  ///
  /// In ar, this message translates to:
  /// **'السعر من الأعلى'**
  String get sortPriceDesc;

  /// Empty state of a product listing (M06).
  ///
  /// In ar, this message translates to:
  /// **'لا توجد منتجات هنا حالياً'**
  String get listingEmpty;

  /// Footer message when loading the next page of a listing failed.
  ///
  /// In ar, this message translates to:
  /// **'تعذّر تحميل المزيد من المنتجات'**
  String get loadMoreFailed;

  /// Search (M07) empty state for a query without results.
  ///
  /// In ar, this message translates to:
  /// **'لا توجد نتائج لـ \"{query}\"'**
  String searchNoResults(String query);

  /// Search (M07) hint when the query is shorter than 2 characters and there is no history.
  ///
  /// In ar, this message translates to:
  /// **'اكتب حرفين على الأقل للبحث'**
  String get searchMinLength;

  /// Search (M07) recent searches header.
  ///
  /// In ar, this message translates to:
  /// **'عمليات البحث الأخيرة'**
  String get recentSearches;

  /// Button that clears all recent searches.
  ///
  /// In ar, this message translates to:
  /// **'مسح الكل'**
  String get clearAll;

  /// Semantic label of the remove button of one recent search.
  ///
  /// In ar, this message translates to:
  /// **'حذف \"{query}\" من عمليات البحث الأخيرة'**
  String removeRecentSearch(String query);

  /// Semantic label of the clear button in the search field.
  ///
  /// In ar, this message translates to:
  /// **'مسح نص البحث'**
  String get clearSearch;

  /// Product card note when the product has more than one variant.
  ///
  /// In ar, this message translates to:
  /// **'أحجام متعددة'**
  String get multipleSizes;

  /// Stock status Available.
  ///
  /// In ar, this message translates to:
  /// **'متوفر'**
  String get stockAvailable;

  /// Stock status LowStock.
  ///
  /// In ar, this message translates to:
  /// **'كمية محدودة'**
  String get stockLow;

  /// Stock status OutOfStock.
  ///
  /// In ar, this message translates to:
  /// **'غير متوفر'**
  String get stockOut;

  /// Product details (M08) state when the product is unknown or no longer visible (404).
  ///
  /// In ar, this message translates to:
  /// **'المنتج غير متاح'**
  String get productUnavailable;

  /// Semantic label of the image placeholder when a product or category has no image.
  ///
  /// In ar, this message translates to:
  /// **'لا توجد صورة'**
  String get noImage;

  /// Semantic label of the product image carousel page indicator.
  ///
  /// In ar, this message translates to:
  /// **'صورة {index} من {count}'**
  String productImageOf(int index, int count);

  /// Start of a product card semantic label: name and displayed price (then semanticsAppend adds multiple sizes and a non-Available stock status).
  ///
  /// In ar, this message translates to:
  /// **'{name}، {price}'**
  String productCardSemantics(String name, String price);

  /// Semantic label of the struck-through list price next to a sale price.
  ///
  /// In ar, this message translates to:
  /// **'بدلاً من {price}'**
  String priceBefore(String price);

  /// Product details (M08) label above the variant chips.
  ///
  /// In ar, this message translates to:
  /// **'الحجم'**
  String get variantsLabel;

  /// Product details (M08) description header.
  ///
  /// In ar, this message translates to:
  /// **'الوصف'**
  String get descriptionTitle;

  /// Sort option: relevance (search results only).
  ///
  /// In ar, this message translates to:
  /// **'الأكثر صلة'**
  String get sortRelevance;

  /// Appends one more part to a semantic label with the Arabic comma, e.g. «جبنة بيضاء، 39.00 ج.م، غير متوفر».
  ///
  /// In ar, this message translates to:
  /// **'{text}، {extra}'**
  String semanticsAppend(String text, String extra);

  /// Bottom bar tab label and the cart screen (M09) app-bar title.
  ///
  /// In ar, this message translates to:
  /// **'السلة'**
  String get navCart;

  /// Semantic label of the cart tab badge: only the number of cart lines (not units); the tab label «السلة» is read with it.
  ///
  /// In ar, this message translates to:
  /// **'{count, plural, =1{منتج واحد} =2{منتجان} few{{count} منتجات} many{{count} منتجاً} other{{count} منتج}}'**
  String cartBadgeSemantics(int count);

  /// Product details (M08) button: adds the selected variant (quantity 1) to the cart.
  ///
  /// In ar, this message translates to:
  /// **'أضف للسلة'**
  String get addToCart;

  /// Product details (M08): disabled add-to-cart button label when the selected variant is out of stock.
  ///
  /// In ar, this message translates to:
  /// **'غير متوفر'**
  String get addToCartOutOfStock;

  /// Snackbar after adding a product to the cart from M08.
  ///
  /// In ar, this message translates to:
  /// **'تمت الإضافة للسلة'**
  String get addedToCart;

  /// Snackbar action after adding to the cart: opens the cart tab.
  ///
  /// In ar, this message translates to:
  /// **'عرض السلة'**
  String get viewCart;

  /// Tooltip/semantic label of the quantity stepper plus button.
  ///
  /// In ar, this message translates to:
  /// **'زيادة الكمية'**
  String get increaseQuantity;

  /// Tooltip/semantic label of the quantity stepper minus button.
  ///
  /// In ar, this message translates to:
  /// **'تقليل الكمية'**
  String get decreaseQuantity;

  /// Tooltip/semantic label of the stepper delete button (shown instead of minus at quantity 1): removes the line.
  ///
  /// In ar, this message translates to:
  /// **'حذف'**
  String get removeFromCart;

  /// Semantic label of the quantity shown in the stepper.
  ///
  /// In ar, this message translates to:
  /// **'الكمية {count}'**
  String quantityValue(int count);

  /// Semantic label of a cart line subtotal.
  ///
  /// In ar, this message translates to:
  /// **'إجمالي المنتج {amount}'**
  String lineSubtotalSemantics(String amount);

  /// Cart (M09) promo-code field label.
  ///
  /// In ar, this message translates to:
  /// **'كود الخصم'**
  String get promoCodeLabel;

  /// Cart (M09) button: applies the entered promo code.
  ///
  /// In ar, this message translates to:
  /// **'تطبيق'**
  String get applyPromoCode;

  /// Cart (M09) button: removes the applied/entered promo code.
  ///
  /// In ar, this message translates to:
  /// **'إزالة'**
  String get removePromoCode;

  /// Semantic label of the entered promo code row: the code and the API message.
  ///
  /// In ar, this message translates to:
  /// **'كود الخصم {code}، {message}'**
  String promoCodeSemantics(String code, String message);

  /// Cart totals: subtotal row label.
  ///
  /// In ar, this message translates to:
  /// **'المجموع'**
  String get cartSubtotal;

  /// Cart totals: delivery fee row label.
  ///
  /// In ar, this message translates to:
  /// **'التوصيل'**
  String get cartDelivery;

  /// Cart totals: delivery fee value when the fee is 0.
  ///
  /// In ar, this message translates to:
  /// **'مجاني'**
  String get deliveryFree;

  /// Cart totals: total row label.
  ///
  /// In ar, this message translates to:
  /// **'الإجمالي'**
  String get cartTotal;

  /// Cart free-delivery progress text: the amount still missing for free delivery (from the quote).
  ///
  /// In ar, this message translates to:
  /// **'أضف {amount} للتوصيل المجاني'**
  String freeDeliveryRemaining(String amount);

  /// Cart free-delivery block when delivery is already free.
  ///
  /// In ar, this message translates to:
  /// **'التوصيل مجاني'**
  String get freeDeliveryReached;

  /// Cart notice when the minimum order is not met (amount from the quote).
  ///
  /// In ar, this message translates to:
  /// **'الحد الأدنى للطلب {amount}'**
  String minimumOrderNotice(String amount);

  /// Empty cart state (M09).
  ///
  /// In ar, this message translates to:
  /// **'سلتك فاضية'**
  String get cartEmpty;

  /// Empty cart button: back to the home tab.
  ///
  /// In ar, this message translates to:
  /// **'تصفح المنتجات'**
  String get browseProducts;

  /// Login prompt bottom sheet title, shown to a guest on a cart action (07 Guest browsing).
  ///
  /// In ar, this message translates to:
  /// **'سجّل دخولك الأول'**
  String get loginPromptTitle;

  /// Login prompt bottom sheet message.
  ///
  /// In ar, this message translates to:
  /// **'سجّل دخولك برقم موبايلك عشان تضيف منتجات للسلة وتطلب.'**
  String get loginPromptMessage;

  /// Button opening M02 phone entry (login prompt, M22 guest view).
  ///
  /// In ar, this message translates to:
  /// **'تسجيل الدخول'**
  String get loginAction;

  /// Login prompt button: closes the sheet and keeps browsing as a guest.
  ///
  /// In ar, this message translates to:
  /// **'لاحقاً'**
  String get later;

  /// M22 guest view title (signed out).
  ///
  /// In ar, this message translates to:
  /// **'أهلاً بيك!'**
  String get accountGuestTitle;

  /// M22 guest view message (signed out).
  ///
  /// In ar, this message translates to:
  /// **'سجّل دخولك برقم موبايلك عشان تستخدم السلة وتتابع طلباتك وعناوينك.'**
  String get accountGuestMessage;

  /// M17 title and the M22 list item that opens it.
  ///
  /// In ar, this message translates to:
  /// **'طلباتي'**
  String get myOrders;

  /// M17 empty state (no orders yet); followed by the browseProducts button.
  ///
  /// In ar, this message translates to:
  /// **'لسه ما طلبتش حاجة'**
  String get ordersEmpty;

  /// M17 card: number of products in the order (itemCount from the API).
  ///
  /// In ar, this message translates to:
  /// **'{count, plural, =1{منتج واحد} =2{منتجان} few{{count} منتجات} many{{count} منتجاً} other{{count} منتج}}'**
  String orderItemCount(int count);

  /// Semantic label of an M17 order card: number, placed date, status, product count, total.
  ///
  /// In ar, this message translates to:
  /// **'طلب {number}، {date}، {status}، {items}، {total}'**
  String orderCardSemantics(
    String number,
    String date,
    String status,
    String items,
    String total,
  );

  /// Order status Pending (chip, timeline; same as admin A05).
  ///
  /// In ar, this message translates to:
  /// **'في انتظار التأكيد'**
  String get orderStatusPending;

  /// Order status Confirmed.
  ///
  /// In ar, this message translates to:
  /// **'تم التأكيد'**
  String get orderStatusConfirmed;

  /// Order status Preparing.
  ///
  /// In ar, this message translates to:
  /// **'جاري التحضير'**
  String get orderStatusPreparing;

  /// Order status OutForDelivery.
  ///
  /// In ar, this message translates to:
  /// **'في الطريق'**
  String get orderStatusOutForDelivery;

  /// Order status Delivered.
  ///
  /// In ar, this message translates to:
  /// **'تم التوصيل'**
  String get orderStatusDelivered;

  /// Order status Cancelled.
  ///
  /// In ar, this message translates to:
  /// **'ملغي'**
  String get orderStatusCancelled;

  /// Order status Returned.
  ///
  /// In ar, this message translates to:
  /// **'مرتجع'**
  String get orderStatusReturned;

  /// Order status not known to this app version (neutral chip).
  ///
  /// In ar, this message translates to:
  /// **'حالة غير معروفة'**
  String get orderStatusUnknown;

  /// M18 app bar title.
  ///
  /// In ar, this message translates to:
  /// **'تفاصيل الطلب'**
  String get orderDetailsTitle;

  /// M18 header: the order number (shown as an LTR island).
  ///
  /// In ar, this message translates to:
  /// **'طلب رقم {number}'**
  String orderNumberLabel(String number);

  /// M18 header: placed date in Cairo (d MMMM yyyy).
  ///
  /// In ar, this message translates to:
  /// **'اتطلب يوم {date}'**
  String orderPlacedOn(String date);

  /// M18 section title above the status timeline.
  ///
  /// In ar, this message translates to:
  /// **'متابعة الطلب'**
  String get orderTimelineTitle;

  /// M18 timeline terminal step of a cancelled order.
  ///
  /// In ar, this message translates to:
  /// **'تم إلغاء الطلب'**
  String get orderTimelineCancelled;

  /// M18 snackbar after the customer cancelled the order successfully.
  ///
  /// In ar, this message translates to:
  /// **'تم إلغاء الطلب'**
  String get orderCancelledSnack;

  /// M18 timeline terminal step of a returned order.
  ///
  /// In ar, this message translates to:
  /// **'تم إرجاع الطلب'**
  String get orderTimelineReturned;

  /// M18 timeline: shown under a step the order has not reached yet.
  ///
  /// In ar, this message translates to:
  /// **'لسه ما حصلش'**
  String get orderTimelineStepPending;

  /// M18 section title above the order items.
  ///
  /// In ar, this message translates to:
  /// **'المنتجات'**
  String get orderItemsTitle;

  /// M18 item: quantity times the unit price actually charged.
  ///
  /// In ar, this message translates to:
  /// **'{quantity} × {price}'**
  String orderLineQuantityPrice(int quantity, String price);

  /// M18 totals: amount to pay on delivery (the order total).
  ///
  /// In ar, this message translates to:
  /// **'المطلوب عند الاستلام'**
  String get orderAmountDue;

  /// M18 section title above the delivery address.
  ///
  /// In ar, this message translates to:
  /// **'عنوان التوصيل'**
  String get orderAddressTitle;

  /// M18 address part: building.
  ///
  /// In ar, this message translates to:
  /// **'عمارة {value}'**
  String orderAddressBuilding(String value);

  /// M18 address part: floor.
  ///
  /// In ar, this message translates to:
  /// **'الدور {value}'**
  String orderAddressFloor(String value);

  /// M18 address part: apartment.
  ///
  /// In ar, this message translates to:
  /// **'شقة {value}'**
  String orderAddressApartment(String value);

  /// M18 section title above the customer's order notes.
  ///
  /// In ar, this message translates to:
  /// **'ملاحظات'**
  String get orderNotesTitle;

  /// M18 button (only when the API allows cancelling) that opens the cancel sheet.
  ///
  /// In ar, this message translates to:
  /// **'إلغاء الطلب'**
  String get cancelOrder;

  /// Cancel sheet title (reason choice).
  ///
  /// In ar, this message translates to:
  /// **'ليه عايز تلغي الطلب؟'**
  String get cancelOrderTitle;

  /// Cancel reason preset; this exact text is sent as the reason.
  ///
  /// In ar, this message translates to:
  /// **'غيرت رأيي'**
  String get cancelReasonChangedMind;

  /// Cancel reason preset; this exact text is sent as the reason.
  ///
  /// In ar, this message translates to:
  /// **'طلبت بالغلط'**
  String get cancelReasonByMistake;

  /// Cancel reason preset; this exact text is sent as the reason.
  ///
  /// In ar, this message translates to:
  /// **'هغير العنوان أو المنتجات'**
  String get cancelReasonChangeOrder;

  /// Cancel reason 'other': shows a required text field; the typed text is sent.
  ///
  /// In ar, this message translates to:
  /// **'سبب آخر'**
  String get cancelReasonOther;

  /// Label of the free-text cancel reason field (max 300 characters).
  ///
  /// In ar, this message translates to:
  /// **'اكتب السبب'**
  String get cancelReasonOtherLabel;

  /// Cancel sheet confirm button.
  ///
  /// In ar, this message translates to:
  /// **'تأكيد الإلغاء'**
  String get confirmCancelOrder;

  /// M18 when the API answers 404 (not the customer's order or unknown id).
  ///
  /// In ar, this message translates to:
  /// **'الطلب ده مش موجود'**
  String get orderNotFound;

  /// M09 full-width button that opens checkout (enabled only when the quote allows it); also the M14 app bar title.
  ///
  /// In ar, this message translates to:
  /// **'إتمام الطلب'**
  String get checkout;

  /// M14 heading of the delivery address card.
  ///
  /// In ar, this message translates to:
  /// **'العنوان'**
  String get checkoutAddressTitle;

  /// M14 address card button: opens the address picker sheet.
  ///
  /// In ar, this message translates to:
  /// **'تغيير'**
  String get checkoutChangeAddress;

  /// M14 address card when the customer has no address: opens the new-address form; the confirm button stays disabled.
  ///
  /// In ar, this message translates to:
  /// **'أضف عنوان التوصيل'**
  String get checkoutAddAddress;

  /// M14 address picker sheet: opens the new-address form, which returns to M14 with the new address selected.
  ///
  /// In ar, this message translates to:
  /// **'إضافة عنوان جديد'**
  String get addNewAddress;

  /// M14 heading of the payment method row.
  ///
  /// In ar, this message translates to:
  /// **'طريقة الدفع'**
  String get checkoutPaymentTitle;

  /// M14 read-only payment method row: cash on delivery is the only method (D-049).
  ///
  /// In ar, this message translates to:
  /// **'الدفع عند الاستلام'**
  String get cashOnDelivery;

  /// M14 optional notes field label (up to 300 characters, with counter).
  ///
  /// In ar, this message translates to:
  /// **'ملاحظات للتوصيل'**
  String get checkoutNotesLabel;

  /// M14 heading of the order summary (line count, lines, totals).
  ///
  /// In ar, this message translates to:
  /// **'ملخص الطلب'**
  String get checkoutSummaryTitle;

  /// M14 bottom button that places the order, with the formatted total of the quote on screen.
  ///
  /// In ar, this message translates to:
  /// **'تأكيد الطلب · {total}'**
  String confirmOrder(String total);

  /// Snackbar when M14 opens and the fresh quote cannot be checked out: back to the cart (07 v1.9).
  ///
  /// In ar, this message translates to:
  /// **'في تغييرات في سلتك، راجعها قبل إتمام الطلب'**
  String get checkoutCartChanged;

  /// M14 dialog title after 409 checkout.price_changed; the dialog shows the new total.
  ///
  /// In ar, this message translates to:
  /// **'تغيّر إجمالي الطلب'**
  String get priceChangedTitle;

  /// M14 price-changed dialog: places the order again with the new total.
  ///
  /// In ar, this message translates to:
  /// **'تأكيد بالإجمالي الجديد'**
  String get confirmNewTotal;

  /// M14 price-changed dialog: goes back to the cart.
  ///
  /// In ar, this message translates to:
  /// **'رجوع للسلة'**
  String get backToCart;

  /// M16 headline after the order was placed.
  ///
  /// In ar, this message translates to:
  /// **'تم استلام طلبك'**
  String get orderPlacedTitle;

  /// M16: the amount to pay in cash on delivery.
  ///
  /// In ar, this message translates to:
  /// **'هتدفع {total} عند الاستلام'**
  String orderPlacedPayOnDelivery(String total);

  /// M16: what happens next.
  ///
  /// In ar, this message translates to:
  /// **'هنراجع طلبك ونأكده في أقرب وقت'**
  String get orderPlacedReview;

  /// M16 button: opens the order details (M18).
  ///
  /// In ar, this message translates to:
  /// **'متابعة الطلب'**
  String get trackOrder;

  /// M16 button: goes to Home.
  ///
  /// In ar, this message translates to:
  /// **'العودة للرئيسية'**
  String get orderPlacedBackHome;

  /// M21 app bar title; M22 list item and M05 bell button label (tooltip/semantics) that open M21.
  ///
  /// In ar, this message translates to:
  /// **'الإشعارات'**
  String get notificationsTitle;

  /// M21 app bar action, shown only when there are unread notifications.
  ///
  /// In ar, this message translates to:
  /// **'تحديد الكل كمقروء'**
  String get markAllRead;

  /// M21 empty state.
  ///
  /// In ar, this message translates to:
  /// **'مفيش إشعارات لحد دلوقتي'**
  String get notificationsEmpty;

  /// Semantic label of the leading dot of an unread M21 item.
  ///
  /// In ar, this message translates to:
  /// **'غير مقروء'**
  String get notificationUnread;

  /// M21 relative time under one minute.
  ///
  /// In ar, this message translates to:
  /// **'الآن'**
  String get timeJustNow;

  /// M21 relative time under one hour (whole minutes).
  ///
  /// In ar, this message translates to:
  /// **'{count, plural, =1{منذ دقيقة} =2{منذ دقيقتين} few{منذ {count} دقائق} other{منذ {count} دقيقة}}'**
  String timeMinutesAgo(int count);

  /// M21 relative time under 24 hours (whole hours).
  ///
  /// In ar, this message translates to:
  /// **'{count, plural, =1{منذ ساعة} =2{منذ ساعتين} few{منذ {count} ساعات} other{منذ {count} ساعة}}'**
  String timeHoursAgo(int count);

  /// M21 relative time on the previous Cairo day (24 hours or more ago).
  ///
  /// In ar, this message translates to:
  /// **'أمس'**
  String get timeYesterday;

  /// Android notification channel name (id `orders`) for order-status pushes, shown in the system notification settings.
  ///
  /// In ar, this message translates to:
  /// **'تحديثات الطلبات'**
  String get pushChannelOrders;

  /// Counter under a text field with an API length limit (M14 notes, M18 cancel reason), counted in UTF-16 code units like the API; Western digits.
  ///
  /// In ar, this message translates to:
  /// **'{count}/{max}'**
  String textLengthCounter(int count, int max);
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
