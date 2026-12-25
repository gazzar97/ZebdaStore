// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'group_reward.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$GroupReward {


/// Create a copy of GroupReward
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$GroupRewardCopyWith<GroupReward> get copyWith => _$GroupRewardCopyWithImpl<GroupReward>(this as GroupReward, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as GroupReward;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is GroupReward&&(identical(other.qualifyingMembers, _this.qualifyingMembers) || other.qualifyingMembers == _this.qualifyingMembers)&&(identical(other.currentTier, _this.currentTier) || other.currentTier == _this.currentTier)&&(identical(other.nextTier, _this.nextTier) || other.nextTier == _this.nextTier)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as GroupReward;
  return Object.hash(runtimeType,_this.qualifyingMembers,_this.currentTier,_this.nextTier,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as GroupReward;
  return 'GroupReward(qualifyingMembers: ${_this.qualifyingMembers}, currentTier: ${_this.currentTier}, nextTier: ${_this.nextTier}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $GroupRewardCopyWith<$Res>  {
  factory $GroupRewardCopyWith(GroupReward value, $Res Function(GroupReward) _then) = _$GroupRewardCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true, fromJson: GroupReward._read_qualifyingMembers, toJson: GroupReward._write_qualifyingMembers) int qualifyingMembers,@JsonKey(required: true) GroupCurrentTier? currentTier,@JsonKey(required: true) GroupNextTier? nextTier,@JsonKey(readValue: GroupReward._extras, fromJson: GroupReward._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});


$GroupCurrentTierCopyWith<$Res>? get currentTier;$GroupNextTierCopyWith<$Res>? get nextTier;

}
/// @nodoc
class _$GroupRewardCopyWithImpl<$Res>
    implements $GroupRewardCopyWith<$Res> {
  _$GroupRewardCopyWithImpl(this._self, this._then);

  final GroupReward _self;
  final $Res Function(GroupReward) _then;

/// Create a copy of GroupReward
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? qualifyingMembers = null,Object? currentTier = freezed,Object? nextTier = freezed,Object? additionalProperties = null,}) {
  return _then(GroupReward(
qualifyingMembers: null == qualifyingMembers ? _self.qualifyingMembers : qualifyingMembers // ignore: cast_nullable_to_non_nullable
as int,currentTier: freezed == currentTier ? _self.currentTier : currentTier // ignore: cast_nullable_to_non_nullable
as GroupCurrentTier?,nextTier: freezed == nextTier ? _self.nextTier : nextTier // ignore: cast_nullable_to_non_nullable
as GroupNextTier?,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}
/// Create a copy of GroupReward
/// with the given fields replaced by the non-null parameter values.
@override
@pragma('vm:prefer-inline')
$GroupCurrentTierCopyWith<$Res>? get currentTier {
    if (_self.currentTier == null) {
    return null;
  }

  return $GroupCurrentTierCopyWith<$Res>(_self.currentTier!, (value) {
    return _then(_self.copyWith(currentTier: value));
  });
}/// Create a copy of GroupReward
/// with the given fields replaced by the non-null parameter values.
@override
@pragma('vm:prefer-inline')
$GroupNextTierCopyWith<$Res>? get nextTier {
    if (_self.nextTier == null) {
    return null;
  }

  return $GroupNextTierCopyWith<$Res>(_self.nextTier!, (value) {
    return _then(_self.copyWith(nextTier: value));
  });
}
}


/// Adds pattern-matching-related methods to [GroupReward].
extension GroupRewardPatterns on GroupReward {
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
