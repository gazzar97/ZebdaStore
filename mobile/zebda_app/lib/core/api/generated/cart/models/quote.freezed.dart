// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'quote.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$Quote {


/// Create a copy of Quote
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$QuoteCopyWith<Quote> get copyWith => _$QuoteCopyWithImpl<Quote>(this as Quote, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as Quote;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is Quote&&const DeepCollectionEquality().equals(other.lines, _this.lines)&&(identical(other.subtotal, _this.subtotal) || other.subtotal == _this.subtotal)&&const DeepCollectionEquality().equals(other.discounts, _this.discounts)&&(identical(other.discountTotal, _this.discountTotal) || other.discountTotal == _this.discountTotal)&&(identical(other.creditApplied, _this.creditApplied) || other.creditApplied == _this.creditApplied)&&(identical(other.creditAvailable, _this.creditAvailable) || other.creditAvailable == _this.creditAvailable)&&(identical(other.deliveryFee, _this.deliveryFee) || other.deliveryFee == _this.deliveryFee)&&(identical(other.freeDeliveryThreshold, _this.freeDeliveryThreshold) || other.freeDeliveryThreshold == _this.freeDeliveryThreshold)&&(identical(other.freeDeliveryRemaining, _this.freeDeliveryRemaining) || other.freeDeliveryRemaining == _this.freeDeliveryRemaining)&&(identical(other.total, _this.total) || other.total == _this.total)&&(identical(other.minimumOrder, _this.minimumOrder) || other.minimumOrder == _this.minimumOrder)&&(identical(other.meetsMinimumOrder, _this.meetsMinimumOrder) || other.meetsMinimumOrder == _this.meetsMinimumOrder)&&(identical(other.canCheckout, _this.canCheckout) || other.canCheckout == _this.canCheckout)&&(identical(other.promoCode, _this.promoCode) || other.promoCode == _this.promoCode)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as Quote;
  return Object.hash(runtimeType,const DeepCollectionEquality().hash(_this.lines),_this.subtotal,const DeepCollectionEquality().hash(_this.discounts),_this.discountTotal,_this.creditApplied,_this.creditAvailable,_this.deliveryFee,_this.freeDeliveryThreshold,_this.freeDeliveryRemaining,_this.total,_this.minimumOrder,_this.meetsMinimumOrder,_this.canCheckout,_this.promoCode,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as Quote;
  return 'Quote(lines: ${_this.lines}, subtotal: ${_this.subtotal}, discounts: ${_this.discounts}, discountTotal: ${_this.discountTotal}, creditApplied: ${_this.creditApplied}, creditAvailable: ${_this.creditAvailable}, deliveryFee: ${_this.deliveryFee}, freeDeliveryThreshold: ${_this.freeDeliveryThreshold}, freeDeliveryRemaining: ${_this.freeDeliveryRemaining}, total: ${_this.total}, minimumOrder: ${_this.minimumOrder}, meetsMinimumOrder: ${_this.meetsMinimumOrder}, canCheckout: ${_this.canCheckout}, promoCode: ${_this.promoCode}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $QuoteCopyWith<$Res>  {
  factory $QuoteCopyWith(Quote value, $Res Function(Quote) _then) = _$QuoteCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) List<QuoteLine> lines,@JsonKey(required: true, disallowNullValue: true, fromJson: Quote._read_subtotal, toJson: Quote._write_subtotal) int subtotal,@JsonKey(required: true, disallowNullValue: true) List<QuoteDiscount> discounts,@JsonKey(required: true, disallowNullValue: true, fromJson: Quote._read_discountTotal, toJson: Quote._write_discountTotal) int discountTotal,@JsonKey(required: true, disallowNullValue: true, fromJson: Quote._read_creditApplied, toJson: Quote._write_creditApplied) int creditApplied,@JsonKey(required: true, disallowNullValue: true, fromJson: Quote._read_creditAvailable, toJson: Quote._write_creditAvailable) int creditAvailable,@JsonKey(required: true, disallowNullValue: true, fromJson: Quote._read_deliveryFee, toJson: Quote._write_deliveryFee) int deliveryFee,@JsonKey(required: true, disallowNullValue: true, fromJson: Quote._read_freeDeliveryThreshold, toJson: Quote._write_freeDeliveryThreshold) int freeDeliveryThreshold,@JsonKey(required: true, disallowNullValue: true, fromJson: Quote._read_freeDeliveryRemaining, toJson: Quote._write_freeDeliveryRemaining) int freeDeliveryRemaining,@JsonKey(required: true, disallowNullValue: true, fromJson: Quote._read_total, toJson: Quote._write_total) int total,@JsonKey(required: true, disallowNullValue: true, fromJson: Quote._read_minimumOrder, toJson: Quote._write_minimumOrder) int minimumOrder,@JsonKey(required: true, disallowNullValue: true) bool meetsMinimumOrder,@JsonKey(required: true, disallowNullValue: true) bool canCheckout,@JsonKey(required: true) QuotePromoCode? promoCode,@JsonKey(readValue: Quote._extras, fromJson: Quote._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});


$QuotePromoCodeCopyWith<$Res>? get promoCode;

}
/// @nodoc
class _$QuoteCopyWithImpl<$Res>
    implements $QuoteCopyWith<$Res> {
  _$QuoteCopyWithImpl(this._self, this._then);

  final Quote _self;
  final $Res Function(Quote) _then;

/// Create a copy of Quote
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? lines = null,Object? subtotal = null,Object? discounts = null,Object? discountTotal = null,Object? creditApplied = null,Object? creditAvailable = null,Object? deliveryFee = null,Object? freeDeliveryThreshold = null,Object? freeDeliveryRemaining = null,Object? total = null,Object? minimumOrder = null,Object? meetsMinimumOrder = null,Object? canCheckout = null,Object? promoCode = freezed,Object? additionalProperties = null,}) {
  return _then(Quote(
lines: null == lines ? _self.lines : lines // ignore: cast_nullable_to_non_nullable
as List<QuoteLine>,subtotal: null == subtotal ? _self.subtotal : subtotal // ignore: cast_nullable_to_non_nullable
as int,discounts: null == discounts ? _self.discounts : discounts // ignore: cast_nullable_to_non_nullable
as List<QuoteDiscount>,discountTotal: null == discountTotal ? _self.discountTotal : discountTotal // ignore: cast_nullable_to_non_nullable
as int,creditApplied: null == creditApplied ? _self.creditApplied : creditApplied // ignore: cast_nullable_to_non_nullable
as int,creditAvailable: null == creditAvailable ? _self.creditAvailable : creditAvailable // ignore: cast_nullable_to_non_nullable
as int,deliveryFee: null == deliveryFee ? _self.deliveryFee : deliveryFee // ignore: cast_nullable_to_non_nullable
as int,freeDeliveryThreshold: null == freeDeliveryThreshold ? _self.freeDeliveryThreshold : freeDeliveryThreshold // ignore: cast_nullable_to_non_nullable
as int,freeDeliveryRemaining: null == freeDeliveryRemaining ? _self.freeDeliveryRemaining : freeDeliveryRemaining // ignore: cast_nullable_to_non_nullable
as int,total: null == total ? _self.total : total // ignore: cast_nullable_to_non_nullable
as int,minimumOrder: null == minimumOrder ? _self.minimumOrder : minimumOrder // ignore: cast_nullable_to_non_nullable
as int,meetsMinimumOrder: null == meetsMinimumOrder ? _self.meetsMinimumOrder : meetsMinimumOrder // ignore: cast_nullable_to_non_nullable
as bool,canCheckout: null == canCheckout ? _self.canCheckout : canCheckout // ignore: cast_nullable_to_non_nullable
as bool,promoCode: freezed == promoCode ? _self.promoCode : promoCode // ignore: cast_nullable_to_non_nullable
as QuotePromoCode?,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}
/// Create a copy of Quote
/// with the given fields replaced by the non-null parameter values.
@override
@pragma('vm:prefer-inline')
$QuotePromoCodeCopyWith<$Res>? get promoCode {
    if (_self.promoCode == null) {
    return null;
  }

  return $QuotePromoCodeCopyWith<$Res>(_self.promoCode!, (value) {
    return _then(_self.copyWith(promoCode: value));
  });
}
}


/// Adds pattern-matching-related methods to [Quote].
extension QuotePatterns on Quote {
/// A variant of `map` that fallback to returning `orElse`.
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case final Subclass value:
///     return ...;
///   case _:
///     return orElse();
/// }
/// ```

@optionalTypeArgs TResult maybeMap<TResult extends Object?>({required TResult orElse(),}){
final _that = this;
switch (_that) {
case _:
  return orElse();

}
}
/// A `switch`-like method, using callbacks.
///
/// Callbacks receives the raw object, upcasted.
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case final Subclass value:
///     return ...;
///   case final Subclass2 value:
///     return ...;
/// }
/// ```

@optionalTypeArgs TResult map<TResult extends Object?>(){
final _that = this;
switch (_that) {
case _:
  throw StateError('Unexpected subclass');

}
}
/// A variant of `map` that fallback to returning `null`.
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case final Subclass value:
///     return ...;
///   case _:
///     return null;
/// }
/// ```

@optionalTypeArgs TResult? mapOrNull<TResult extends Object?>(){
final _that = this;
switch (_that) {
case _:
  return null;

}
}
/// A variant of `when` that fallback to an `orElse` callback.
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case Subclass(:final field):
///     return ...;
///   case _:
///     return orElse();
/// }
/// ```

@optionalTypeArgs TResult maybeWhen<TResult extends Object?>({required TResult orElse(),}) {final _that = this;
switch (_that) {
case _:
  return orElse();

}
}
/// A `switch`-like method, using callbacks.
///
/// As opposed to `map`, this offers destructuring.
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case Subclass(:final field):
///     return ...;
///   case Subclass2(:final field2):
///     return ...;
/// }
/// ```

@optionalTypeArgs TResult when<TResult extends Object?>() {final _that = this;
switch (_that) {
case _:
  throw StateError('Unexpected subclass');

}
}
/// A variant of `when` that fallback to returning `null`
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case Subclass(:final field):
///     return ...;
///   case _:
///     return null;
/// }
/// ```

@optionalTypeArgs TResult? whenOrNull<TResult extends Object?>() {final _that = this;
switch (_that) {
case _:
  return null;

}
}

}

// dart format on
