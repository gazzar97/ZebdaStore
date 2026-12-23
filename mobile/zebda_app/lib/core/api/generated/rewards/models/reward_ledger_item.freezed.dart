// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'reward_ledger_item.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$RewardLedgerItem {


/// Create a copy of RewardLedgerItem
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$RewardLedgerItemCopyWith<RewardLedgerItem> get copyWith => _$RewardLedgerItemCopyWithImpl<RewardLedgerItem>(this as RewardLedgerItem, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as RewardLedgerItem;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is RewardLedgerItem&&(identical(other.id, _this.id) || other.id == _this.id)&&(identical(other.type, _this.type) || other.type == _this.type)&&(identical(other.state, _this.state) || other.state == _this.state)&&(identical(other.amount, _this.amount) || other.amount == _this.amount)&&(identical(other.label, _this.label) || other.label == _this.label)&&(identical(other.orderNumber, _this.orderNumber) || other.orderNumber == _this.orderNumber)&&(identical(other.expiresAt, _this.expiresAt) || other.expiresAt == _this.expiresAt)&&(identical(other.createdAt, _this.createdAt) || other.createdAt == _this.createdAt)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as RewardLedgerItem;
  return Object.hash(runtimeType,_this.id,_this.type,_this.state,_this.amount,_this.label,_this.orderNumber,_this.expiresAt,_this.createdAt,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as RewardLedgerItem;
  return 'RewardLedgerItem(id: ${_this.id}, type: ${_this.type}, state: ${_this.state}, amount: ${_this.amount}, label: ${_this.label}, orderNumber: ${_this.orderNumber}, expiresAt: ${_this.expiresAt}, createdAt: ${_this.createdAt}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $RewardLedgerItemCopyWith<$Res>  {
  factory $RewardLedgerItemCopyWith(RewardLedgerItem value, $Res Function(RewardLedgerItem) _then) = _$RewardLedgerItemCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String id,@JsonKey(required: true, disallowNullValue: true, fromJson: RewardLedgerItem._read_type, toJson: RewardLedgerItem._write_type) RewardEntryType type,@JsonKey(required: true, disallowNullValue: true, fromJson: RewardLedgerItem._read_state, toJson: RewardLedgerItem._write_state) RewardEntryState state,@JsonKey(required: true, disallowNullValue: true, fromJson: RewardLedgerItem._read_amount, toJson: RewardLedgerItem._write_amount) int amount,@JsonKey(required: true, disallowNullValue: true) String label,@JsonKey(required: true) String? orderNumber,@JsonKey(required: true, fromJson: RewardLedgerItem._read_expiresAt, toJson: RewardLedgerItem._write_expiresAt) DateTime? expiresAt,@JsonKey(required: true, disallowNullValue: true, fromJson: RewardLedgerItem._read_createdAt, toJson: RewardLedgerItem._write_createdAt) DateTime createdAt,@JsonKey(readValue: RewardLedgerItem._extras, fromJson: RewardLedgerItem._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$RewardLedgerItemCopyWithImpl<$Res>
    implements $RewardLedgerItemCopyWith<$Res> {
  _$RewardLedgerItemCopyWithImpl(this._self, this._then);

  final RewardLedgerItem _self;
  final $Res Function(RewardLedgerItem) _then;

/// Create a copy of RewardLedgerItem
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? id = null,Object? type = null,Object? state = null,Object? amount = null,Object? label = null,Object? orderNumber = freezed,Object? expiresAt = freezed,Object? createdAt = null,Object? additionalProperties = null,}) {
  return _then(RewardLedgerItem(
id: null == id ? _self.id : id // ignore: cast_nullable_to_non_nullable
as String,type: null == type ? _self.type : type // ignore: cast_nullable_to_non_nullable
as RewardEntryType,state: null == state ? _self.state : state // ignore: cast_nullable_to_non_nullable
as RewardEntryState,amount: null == amount ? _self.amount : amount // ignore: cast_nullable_to_non_nullable
as int,label: null == label ? _self.label : label // ignore: cast_nullable_to_non_nullable
as String,orderNumber: freezed == orderNumber ? _self.orderNumber : orderNumber // ignore: cast_nullable_to_non_nullable
as String?,expiresAt: freezed == expiresAt ? _self.expiresAt : expiresAt // ignore: cast_nullable_to_non_nullable
as DateTime?,createdAt: null == createdAt ? _self.createdAt : createdAt // ignore: cast_nullable_to_non_nullable
as DateTime,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [RewardLedgerItem].
extension RewardLedgerItemPatterns on RewardLedgerItem {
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
