// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'quote_line.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$QuoteLine {


/// Create a copy of QuoteLine
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$QuoteLineCopyWith<QuoteLine> get copyWith => _$QuoteLineCopyWithImpl<QuoteLine>(this as QuoteLine, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as QuoteLine;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is QuoteLine&&(identical(other.variantId, _this.variantId) || other.variantId == _this.variantId)&&(identical(other.productId, _this.productId) || other.productId == _this.productId)&&(identical(other.productName, _this.productName) || other.productName == _this.productName)&&(identical(other.variantName, _this.variantName) || other.variantName == _this.variantName)&&(identical(other.imageUrl, _this.imageUrl) || other.imageUrl == _this.imageUrl)&&(identical(other.quantity, _this.quantity) || other.quantity == _this.quantity)&&(identical(other.unitPrice, _this.unitPrice) || other.unitPrice == _this.unitPrice)&&(identical(other.unitSalePrice, _this.unitSalePrice) || other.unitSalePrice == _this.unitSalePrice)&&(identical(other.lineSubtotal, _this.lineSubtotal) || other.lineSubtotal == _this.lineSubtotal)&&(identical(other.availability, _this.availability) || other.availability == _this.availability)&&(identical(other.maxPerOrder, _this.maxPerOrder) || other.maxPerOrder == _this.maxPerOrder)&&(identical(other.issue, _this.issue) || other.issue == _this.issue)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as QuoteLine;
  return Object.hash(runtimeType,_this.variantId,_this.productId,_this.productName,_this.variantName,_this.imageUrl,_this.quantity,_this.unitPrice,_this.unitSalePrice,_this.lineSubtotal,_this.availability,_this.maxPerOrder,_this.issue,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as QuoteLine;
  return 'QuoteLine(variantId: ${_this.variantId}, productId: ${_this.productId}, productName: ${_this.productName}, variantName: ${_this.variantName}, imageUrl: ${_this.imageUrl}, quantity: ${_this.quantity}, unitPrice: ${_this.unitPrice}, unitSalePrice: ${_this.unitSalePrice}, lineSubtotal: ${_this.lineSubtotal}, availability: ${_this.availability}, maxPerOrder: ${_this.maxPerOrder}, issue: ${_this.issue}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $QuoteLineCopyWith<$Res>  {
  factory $QuoteLineCopyWith(QuoteLine value, $Res Function(QuoteLine) _then) = _$QuoteLineCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String variantId,@JsonKey(required: true, disallowNullValue: true) String productId,@JsonKey(required: true, disallowNullValue: true) String productName,@JsonKey(required: true, disallowNullValue: true) String variantName,@JsonKey(required: true) String? imageUrl,@JsonKey(required: true, disallowNullValue: true, fromJson: QuoteLine._read_quantity, toJson: QuoteLine._write_quantity) int quantity,@JsonKey(required: true, disallowNullValue: true, fromJson: QuoteLine._read_unitPrice, toJson: QuoteLine._write_unitPrice) int unitPrice,@JsonKey(required: true, fromJson: QuoteLine._read_unitSalePrice, toJson: QuoteLine._write_unitSalePrice) int? unitSalePrice,@JsonKey(required: true, disallowNullValue: true, fromJson: QuoteLine._read_lineSubtotal, toJson: QuoteLine._write_lineSubtotal) int lineSubtotal,@JsonKey(required: true, disallowNullValue: true, fromJson: QuoteLine._read_availability, toJson: QuoteLine._write_availability) LineAvailability availability,@JsonKey(required: true, fromJson: QuoteLine._read_maxPerOrder, toJson: QuoteLine._write_maxPerOrder) int? maxPerOrder,@JsonKey(required: true) QuoteLineIssue? issue,@JsonKey(readValue: QuoteLine._extras, fromJson: QuoteLine._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});


$QuoteLineIssueCopyWith<$Res>? get issue;

}
/// @nodoc
class _$QuoteLineCopyWithImpl<$Res>
    implements $QuoteLineCopyWith<$Res> {
  _$QuoteLineCopyWithImpl(this._self, this._then);

  final QuoteLine _self;
  final $Res Function(QuoteLine) _then;

/// Create a copy of QuoteLine
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? variantId = null,Object? productId = null,Object? productName = null,Object? variantName = null,Object? imageUrl = freezed,Object? quantity = null,Object? unitPrice = null,Object? unitSalePrice = freezed,Object? lineSubtotal = null,Object? availability = null,Object? maxPerOrder = freezed,Object? issue = freezed,Object? additionalProperties = null,}) {
  return _then(QuoteLine(
variantId: null == variantId ? _self.variantId : variantId // ignore: cast_nullable_to_non_nullable
as String,productId: null == productId ? _self.productId : productId // ignore: cast_nullable_to_non_nullable
as String,productName: null == productName ? _self.productName : productName // ignore: cast_nullable_to_non_nullable
as String,variantName: null == variantName ? _self.variantName : variantName // ignore: cast_nullable_to_non_nullable
as String,imageUrl: freezed == imageUrl ? _self.imageUrl : imageUrl // ignore: cast_nullable_to_non_nullable
as String?,quantity: null == quantity ? _self.quantity : quantity // ignore: cast_nullable_to_non_nullable
as int,unitPrice: null == unitPrice ? _self.unitPrice : unitPrice // ignore: cast_nullable_to_non_nullable
as int,unitSalePrice: freezed == unitSalePrice ? _self.unitSalePrice : unitSalePrice // ignore: cast_nullable_to_non_nullable
as int?,lineSubtotal: null == lineSubtotal ? _self.lineSubtotal : lineSubtotal // ignore: cast_nullable_to_non_nullable
as int,availability: null == availability ? _self.availability : availability // ignore: cast_nullable_to_non_nullable
as LineAvailability,maxPerOrder: freezed == maxPerOrder ? _self.maxPerOrder : maxPerOrder // ignore: cast_nullable_to_non_nullable
as int?,issue: freezed == issue ? _self.issue : issue // ignore: cast_nullable_to_non_nullable
as QuoteLineIssue?,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}
/// Create a copy of QuoteLine
/// with the given fields replaced by the non-null parameter values.
@override
@pragma('vm:prefer-inline')
$QuoteLineIssueCopyWith<$Res>? get issue {
    if (_self.issue == null) {
    return null;
  }

  return $QuoteLineIssueCopyWith<$Res>(_self.issue!, (value) {
    return _then(_self.copyWith(issue: value));
  });
}
}


/// Adds pattern-matching-related methods to [QuoteLine].
extension QuoteLinePatterns on QuoteLine {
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
