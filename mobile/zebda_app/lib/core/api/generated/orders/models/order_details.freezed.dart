// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'order_details.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$OrderDetails {


/// Create a copy of OrderDetails
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$OrderDetailsCopyWith<OrderDetails> get copyWith => _$OrderDetailsCopyWithImpl<OrderDetails>(this as OrderDetails, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as OrderDetails;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is OrderDetails&&(identical(other.id, _this.id) || other.id == _this.id)&&(identical(other.orderNumber, _this.orderNumber) || other.orderNumber == _this.orderNumber)&&(identical(other.status, _this.status) || other.status == _this.status)&&(identical(other.placedAt, _this.placedAt) || other.placedAt == _this.placedAt)&&const DeepCollectionEquality().equals(other.items, _this.items)&&const DeepCollectionEquality().equals(other.discounts, _this.discounts)&&(identical(other.subtotal, _this.subtotal) || other.subtotal == _this.subtotal)&&(identical(other.discountTotal, _this.discountTotal) || other.discountTotal == _this.discountTotal)&&(identical(other.creditApplied, _this.creditApplied) || other.creditApplied == _this.creditApplied)&&(identical(other.deliveryFee, _this.deliveryFee) || other.deliveryFee == _this.deliveryFee)&&(identical(other.total, _this.total) || other.total == _this.total)&&(identical(other.promoCode, _this.promoCode) || other.promoCode == _this.promoCode)&&(identical(other.notes, _this.notes) || other.notes == _this.notes)&&(identical(other.deliveryAddress, _this.deliveryAddress) || other.deliveryAddress == _this.deliveryAddress)&&const DeepCollectionEquality().equals(other.timeline, _this.timeline)&&(identical(other.canCancel, _this.canCancel) || other.canCancel == _this.canCancel)&&(identical(other.cancellationReason, _this.cancellationReason) || other.cancellationReason == _this.cancellationReason)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as OrderDetails;
  return Object.hash(runtimeType,_this.id,_this.orderNumber,_this.status,_this.placedAt,const DeepCollectionEquality().hash(_this.items),const DeepCollectionEquality().hash(_this.discounts),_this.subtotal,_this.discountTotal,_this.creditApplied,_this.deliveryFee,_this.total,_this.promoCode,_this.notes,_this.deliveryAddress,const DeepCollectionEquality().hash(_this.timeline),_this.canCancel,_this.cancellationReason,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as OrderDetails;
  return 'OrderDetails(id: ${_this.id}, orderNumber: ${_this.orderNumber}, status: ${_this.status}, placedAt: ${_this.placedAt}, items: ${_this.items}, discounts: ${_this.discounts}, subtotal: ${_this.subtotal}, discountTotal: ${_this.discountTotal}, creditApplied: ${_this.creditApplied}, deliveryFee: ${_this.deliveryFee}, total: ${_this.total}, promoCode: ${_this.promoCode}, notes: ${_this.notes}, deliveryAddress: ${_this.deliveryAddress}, timeline: ${_this.timeline}, canCancel: ${_this.canCancel}, cancellationReason: ${_this.cancellationReason}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $OrderDetailsCopyWith<$Res>  {
  factory $OrderDetailsCopyWith(OrderDetails value, $Res Function(OrderDetails) _then) = _$OrderDetailsCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String id,@JsonKey(required: true, disallowNullValue: true) String orderNumber,@JsonKey(required: true, disallowNullValue: true, fromJson: OrderDetails._read_status, toJson: OrderDetails._write_status) OrderStatus status,@JsonKey(required: true, disallowNullValue: true, fromJson: OrderDetails._read_placedAt, toJson: OrderDetails._write_placedAt) DateTime placedAt,@JsonKey(required: true, disallowNullValue: true) List<OrderItemResponse> items,@JsonKey(required: true, disallowNullValue: true) List<OrderDiscountResponse> discounts,@JsonKey(required: true, disallowNullValue: true, fromJson: OrderDetails._read_subtotal, toJson: OrderDetails._write_subtotal) int subtotal,@JsonKey(required: true, disallowNullValue: true, fromJson: OrderDetails._read_discountTotal, toJson: OrderDetails._write_discountTotal) int discountTotal,@JsonKey(required: true, disallowNullValue: true, fromJson: OrderDetails._read_creditApplied, toJson: OrderDetails._write_creditApplied) int creditApplied,@JsonKey(required: true, disallowNullValue: true, fromJson: OrderDetails._read_deliveryFee, toJson: OrderDetails._write_deliveryFee) int deliveryFee,@JsonKey(required: true, disallowNullValue: true, fromJson: OrderDetails._read_total, toJson: OrderDetails._write_total) int total,@JsonKey(required: true) String? promoCode,@JsonKey(required: true) String? notes,@JsonKey(required: true, disallowNullValue: true) OrderAddressResponse deliveryAddress,@JsonKey(required: true, disallowNullValue: true) List<OrderTimelineEntry> timeline,@JsonKey(required: true, disallowNullValue: true) bool canCancel,@JsonKey(required: true) String? cancellationReason,@JsonKey(readValue: OrderDetails._extras, fromJson: OrderDetails._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});


$OrderAddressResponseCopyWith<$Res> get deliveryAddress;

}
/// @nodoc
class _$OrderDetailsCopyWithImpl<$Res>
    implements $OrderDetailsCopyWith<$Res> {
  _$OrderDetailsCopyWithImpl(this._self, this._then);

  final OrderDetails _self;
  final $Res Function(OrderDetails) _then;

/// Create a copy of OrderDetails
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? id = null,Object? orderNumber = null,Object? status = null,Object? placedAt = null,Object? items = null,Object? discounts = null,Object? subtotal = null,Object? discountTotal = null,Object? creditApplied = null,Object? deliveryFee = null,Object? total = null,Object? promoCode = freezed,Object? notes = freezed,Object? deliveryAddress = null,Object? timeline = null,Object? canCancel = null,Object? cancellationReason = freezed,Object? additionalProperties = null,}) {
  return _then(OrderDetails(
id: null == id ? _self.id : id // ignore: cast_nullable_to_non_nullable
as String,orderNumber: null == orderNumber ? _self.orderNumber : orderNumber // ignore: cast_nullable_to_non_nullable
as String,status: null == status ? _self.status : status // ignore: cast_nullable_to_non_nullable
as OrderStatus,placedAt: null == placedAt ? _self.placedAt : placedAt // ignore: cast_nullable_to_non_nullable
as DateTime,items: null == items ? _self.items : items // ignore: cast_nullable_to_non_nullable
as List<OrderItemResponse>,discounts: null == discounts ? _self.discounts : discounts // ignore: cast_nullable_to_non_nullable
as List<OrderDiscountResponse>,subtotal: null == subtotal ? _self.subtotal : subtotal // ignore: cast_nullable_to_non_nullable
as int,discountTotal: null == discountTotal ? _self.discountTotal : discountTotal // ignore: cast_nullable_to_non_nullable
as int,creditApplied: null == creditApplied ? _self.creditApplied : creditApplied // ignore: cast_nullable_to_non_nullable
as int,deliveryFee: null == deliveryFee ? _self.deliveryFee : deliveryFee // ignore: cast_nullable_to_non_nullable
as int,total: null == total ? _self.total : total // ignore: cast_nullable_to_non_nullable
as int,promoCode: freezed == promoCode ? _self.promoCode : promoCode // ignore: cast_nullable_to_non_nullable
as String?,notes: freezed == notes ? _self.notes : notes // ignore: cast_nullable_to_non_nullable
as String?,deliveryAddress: null == deliveryAddress ? _self.deliveryAddress : deliveryAddress // ignore: cast_nullable_to_non_nullable
as OrderAddressResponse,timeline: null == timeline ? _self.timeline : timeline // ignore: cast_nullable_to_non_nullable
as List<OrderTimelineEntry>,canCancel: null == canCancel ? _self.canCancel : canCancel // ignore: cast_nullable_to_non_nullable
as bool,cancellationReason: freezed == cancellationReason ? _self.cancellationReason : cancellationReason // ignore: cast_nullable_to_non_nullable
as String?,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}
/// Create a copy of OrderDetails
/// with the given fields replaced by the non-null parameter values.
@override
@pragma('vm:prefer-inline')
$OrderAddressResponseCopyWith<$Res> get deliveryAddress {
  
  return $OrderAddressResponseCopyWith<$Res>(_self.deliveryAddress, (value) {
    return _then(_self.copyWith(deliveryAddress: value));
  });
}
}


/// Adds pattern-matching-related methods to [OrderDetails].
extension OrderDetailsPatterns on OrderDetails {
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
