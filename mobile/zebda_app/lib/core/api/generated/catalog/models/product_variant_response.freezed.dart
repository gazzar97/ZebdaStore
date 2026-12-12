// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'product_variant_response.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$ProductVariantResponse {


/// Create a copy of ProductVariantResponse
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$ProductVariantResponseCopyWith<ProductVariantResponse> get copyWith => _$ProductVariantResponseCopyWithImpl<ProductVariantResponse>(this as ProductVariantResponse, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as ProductVariantResponse;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is ProductVariantResponse&&(identical(other.id, _this.id) || other.id == _this.id)&&(identical(other.name, _this.name) || other.name == _this.name)&&(identical(other.price, _this.price) || other.price == _this.price)&&(identical(other.salePrice, _this.salePrice) || other.salePrice == _this.salePrice)&&(identical(other.saleEndsAt, _this.saleEndsAt) || other.saleEndsAt == _this.saleEndsAt)&&(identical(other.availability, _this.availability) || other.availability == _this.availability)&&(identical(other.maxPerOrder, _this.maxPerOrder) || other.maxPerOrder == _this.maxPerOrder)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as ProductVariantResponse;
  return Object.hash(runtimeType,_this.id,_this.name,_this.price,_this.salePrice,_this.saleEndsAt,_this.availability,_this.maxPerOrder,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as ProductVariantResponse;
  return 'ProductVariantResponse(id: ${_this.id}, name: ${_this.name}, price: ${_this.price}, salePrice: ${_this.salePrice}, saleEndsAt: ${_this.saleEndsAt}, availability: ${_this.availability}, maxPerOrder: ${_this.maxPerOrder}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $ProductVariantResponseCopyWith<$Res>  {
  factory $ProductVariantResponseCopyWith(ProductVariantResponse value, $Res Function(ProductVariantResponse) _then) = _$ProductVariantResponseCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String id,@JsonKey(required: true, disallowNullValue: true) String name,@JsonKey(required: true, disallowNullValue: true, fromJson: ProductVariantResponse._read_price, toJson: ProductVariantResponse._write_price) int price,@JsonKey(required: true, fromJson: ProductVariantResponse._read_salePrice, toJson: ProductVariantResponse._write_salePrice) int? salePrice,@JsonKey(required: true, fromJson: ProductVariantResponse._read_saleEndsAt, toJson: ProductVariantResponse._write_saleEndsAt) DateTime? saleEndsAt,@JsonKey(required: true, disallowNullValue: true, fromJson: ProductVariantResponse._read_availability, toJson: ProductVariantResponse._write_availability) StockStatus availability,@JsonKey(required: true, fromJson: ProductVariantResponse._read_maxPerOrder, toJson: ProductVariantResponse._write_maxPerOrder) int? maxPerOrder,@JsonKey(readValue: ProductVariantResponse._extras, fromJson: ProductVariantResponse._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$ProductVariantResponseCopyWithImpl<$Res>
    implements $ProductVariantResponseCopyWith<$Res> {
  _$ProductVariantResponseCopyWithImpl(this._self, this._then);

  final ProductVariantResponse _self;
  final $Res Function(ProductVariantResponse) _then;

/// Create a copy of ProductVariantResponse
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? id = null,Object? name = null,Object? price = null,Object? salePrice = freezed,Object? saleEndsAt = freezed,Object? availability = null,Object? maxPerOrder = freezed,Object? additionalProperties = null,}) {
  return _then(ProductVariantResponse(
id: null == id ? _self.id : id // ignore: cast_nullable_to_non_nullable
as String,name: null == name ? _self.name : name // ignore: cast_nullable_to_non_nullable
as String,price: null == price ? _self.price : price // ignore: cast_nullable_to_non_nullable
as int,salePrice: freezed == salePrice ? _self.salePrice : salePrice // ignore: cast_nullable_to_non_nullable
as int?,saleEndsAt: freezed == saleEndsAt ? _self.saleEndsAt : saleEndsAt // ignore: cast_nullable_to_non_nullable
as DateTime?,availability: null == availability ? _self.availability : availability // ignore: cast_nullable_to_non_nullable
as StockStatus,maxPerOrder: freezed == maxPerOrder ? _self.maxPerOrder : maxPerOrder // ignore: cast_nullable_to_non_nullable
as int?,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [ProductVariantResponse].
extension ProductVariantResponsePatterns on ProductVariantResponse {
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
