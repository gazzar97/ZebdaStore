// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'product_card.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$ProductCard {


/// Create a copy of ProductCard
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$ProductCardCopyWith<ProductCard> get copyWith => _$ProductCardCopyWithImpl<ProductCard>(this as ProductCard, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as ProductCard;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is ProductCard&&(identical(other.id, _this.id) || other.id == _this.id)&&(identical(other.name, _this.name) || other.name == _this.name)&&(identical(other.imageUrl, _this.imageUrl) || other.imageUrl == _this.imageUrl)&&(identical(other.fromPrice, _this.fromPrice) || other.fromPrice == _this.fromPrice)&&(identical(other.fromSalePrice, _this.fromSalePrice) || other.fromSalePrice == _this.fromSalePrice)&&(identical(other.hasMultipleVariants, _this.hasMultipleVariants) || other.hasMultipleVariants == _this.hasMultipleVariants)&&(identical(other.availability, _this.availability) || other.availability == _this.availability)&&const DeepCollectionEquality().equals(other.promotionBadges, _this.promotionBadges)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as ProductCard;
  return Object.hash(runtimeType,_this.id,_this.name,_this.imageUrl,_this.fromPrice,_this.fromSalePrice,_this.hasMultipleVariants,_this.availability,const DeepCollectionEquality().hash(_this.promotionBadges),const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as ProductCard;
  return 'ProductCard(id: ${_this.id}, name: ${_this.name}, imageUrl: ${_this.imageUrl}, fromPrice: ${_this.fromPrice}, fromSalePrice: ${_this.fromSalePrice}, hasMultipleVariants: ${_this.hasMultipleVariants}, availability: ${_this.availability}, promotionBadges: ${_this.promotionBadges}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $ProductCardCopyWith<$Res>  {
  factory $ProductCardCopyWith(ProductCard value, $Res Function(ProductCard) _then) = _$ProductCardCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String id,@JsonKey(required: true, disallowNullValue: true) String name,@JsonKey(required: true) String? imageUrl,@JsonKey(required: true, disallowNullValue: true, fromJson: ProductCard._read_fromPrice, toJson: ProductCard._write_fromPrice) int fromPrice,@JsonKey(required: true, fromJson: ProductCard._read_fromSalePrice, toJson: ProductCard._write_fromSalePrice) int? fromSalePrice,@JsonKey(required: true, disallowNullValue: true) bool hasMultipleVariants,@JsonKey(required: true, disallowNullValue: true, fromJson: ProductCard._read_availability, toJson: ProductCard._write_availability) StockStatus availability,@JsonKey(required: true, disallowNullValue: true) List<String> promotionBadges,@JsonKey(readValue: ProductCard._extras, fromJson: ProductCard._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$ProductCardCopyWithImpl<$Res>
    implements $ProductCardCopyWith<$Res> {
  _$ProductCardCopyWithImpl(this._self, this._then);

  final ProductCard _self;
  final $Res Function(ProductCard) _then;

/// Create a copy of ProductCard
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? id = null,Object? name = null,Object? imageUrl = freezed,Object? fromPrice = null,Object? fromSalePrice = freezed,Object? hasMultipleVariants = null,Object? availability = null,Object? promotionBadges = null,Object? additionalProperties = null,}) {
  return _then(ProductCard(
id: null == id ? _self.id : id // ignore: cast_nullable_to_non_nullable
as String,name: null == name ? _self.name : name // ignore: cast_nullable_to_non_nullable
as String,imageUrl: freezed == imageUrl ? _self.imageUrl : imageUrl // ignore: cast_nullable_to_non_nullable
as String?,fromPrice: null == fromPrice ? _self.fromPrice : fromPrice // ignore: cast_nullable_to_non_nullable
as int,fromSalePrice: freezed == fromSalePrice ? _self.fromSalePrice : fromSalePrice // ignore: cast_nullable_to_non_nullable
as int?,hasMultipleVariants: null == hasMultipleVariants ? _self.hasMultipleVariants : hasMultipleVariants // ignore: cast_nullable_to_non_nullable
as bool,availability: null == availability ? _self.availability : availability // ignore: cast_nullable_to_non_nullable
as StockStatus,promotionBadges: null == promotionBadges ? _self.promotionBadges : promotionBadges // ignore: cast_nullable_to_non_nullable
as List<String>,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [ProductCard].
extension ProductCardPatterns on ProductCard {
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
