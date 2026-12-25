// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'group_next_tier.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$GroupNextTier {


/// Create a copy of GroupNextTier
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$GroupNextTierCopyWith<GroupNextTier> get copyWith => _$GroupNextTierCopyWithImpl<GroupNextTier>(this as GroupNextTier, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as GroupNextTier;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is GroupNextTier&&(identical(other.qualifyingMembers, _this.qualifyingMembers) || other.qualifyingMembers == _this.qualifyingMembers)&&(identical(other.text, _this.text) || other.text == _this.text)&&(identical(other.membersNeeded, _this.membersNeeded) || other.membersNeeded == _this.membersNeeded)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as GroupNextTier;
  return Object.hash(runtimeType,_this.qualifyingMembers,_this.text,_this.membersNeeded,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as GroupNextTier;
  return 'GroupNextTier(qualifyingMembers: ${_this.qualifyingMembers}, text: ${_this.text}, membersNeeded: ${_this.membersNeeded}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $GroupNextTierCopyWith<$Res>  {
  factory $GroupNextTierCopyWith(GroupNextTier value, $Res Function(GroupNextTier) _then) = _$GroupNextTierCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true, fromJson: GroupNextTier._read_qualifyingMembers, toJson: GroupNextTier._write_qualifyingMembers) int qualifyingMembers,@JsonKey(required: true, disallowNullValue: true) String text,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupNextTier._read_membersNeeded, toJson: GroupNextTier._write_membersNeeded) int membersNeeded,@JsonKey(readValue: GroupNextTier._extras, fromJson: GroupNextTier._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$GroupNextTierCopyWithImpl<$Res>
    implements $GroupNextTierCopyWith<$Res> {
  _$GroupNextTierCopyWithImpl(this._self, this._then);

  final GroupNextTier _self;
  final $Res Function(GroupNextTier) _then;

/// Create a copy of GroupNextTier
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? qualifyingMembers = null,Object? text = null,Object? membersNeeded = null,Object? additionalProperties = null,}) {
  return _then(GroupNextTier(
qualifyingMembers: null == qualifyingMembers ? _self.qualifyingMembers : qualifyingMembers // ignore: cast_nullable_to_non_nullable
as int,text: null == text ? _self.text : text // ignore: cast_nullable_to_non_nullable
as String,membersNeeded: null == membersNeeded ? _self.membersNeeded : membersNeeded // ignore: cast_nullable_to_non_nullable
as int,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [GroupNextTier].
extension GroupNextTierPatterns on GroupNextTier {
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
