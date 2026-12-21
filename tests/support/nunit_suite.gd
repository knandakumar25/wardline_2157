## Base class for the GdUnit4 suites that were ported from NUnit by tools/convert/nunit2gd.py.
##
## The ported test bodies call the small `nu_*` helpers below, one per NUnit constraint that the old
## tests used (`Is.EqualTo`, `Is.True`, `Does.Contain`, ...). Keeping the same helper names in every
## ported suite lets the translator stay mechanical and keeps each assertion on one readable line.
## Every helper reports through GdUnit4, so a failure shows the test name and line as usual.
##
## The class has no `class_name`; suites extend it by path.
extends GdUnitTestSuite


## True when two values are equal the way NUnit's `Is.EqualTo` sees them: arrays compare element by
## element, whole numbers and floats compare by value, everything else with `==`.
static func _same(actual: Variant, expected: Variant) -> bool:
	var actual_is_list := actual is Array or actual is PackedStringArray or actual is PackedInt32Array \
			or actual is PackedFloat32Array or actual is PackedVector2Array
	var expected_is_list := expected is Array or expected is PackedStringArray or expected is PackedInt32Array \
			or expected is PackedFloat32Array or expected is PackedVector2Array
	if actual_is_list and expected_is_list:
		if actual.size() != expected.size():
			return false
		for i in actual.size():
			if not _same(actual[i], expected[i]):
				return false
		return true
	if (actual is int or actual is float) and (expected is int or expected is float):
		return is_equal_approx(float(actual), float(expected)) if (actual is float or expected is float) \
				else int(actual) == int(expected)
	return actual == expected


## Fails the test with [param message] (or a default text built from [param fallback]).
func _fail(fallback: String, message: String) -> void:
	assert_bool(false).override_failure_message(message if not message.is_empty() else fallback).is_true()


## NUnit `Assert.That(actual, Is.EqualTo(expected))`.
func nu_equal(actual: Variant, expected: Variant, message: String = "") -> void:
	if not _same(actual, expected):
		_fail("Expected %s but was %s" % [str(expected), str(actual)], message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.EqualTo(expected).Within(tolerance)`.
func nu_within(actual: Variant, expected: Variant, tolerance: float, message: String = "") -> void:
	if absf(float(actual) - float(expected)) > tolerance:
		_fail("Expected %s within %s but was %s" % [str(expected), str(tolerance), str(actual)], message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.Not.EqualTo(expected)`.
func nu_not_equal(actual: Variant, expected: Variant, message: String = "") -> void:
	if _same(actual, expected):
		_fail("Expected a value different from %s" % str(expected), message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.True`.
func nu_true(actual: Variant, message: String = "") -> void:
	if actual != true:
		_fail("Expected true but was %s" % str(actual), message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.False`.
func nu_false(actual: Variant, message: String = "") -> void:
	if actual != false:
		_fail("Expected false but was %s" % str(actual), message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.Null`.
func nu_null(actual: Variant, message: String = "") -> void:
	if actual != null:
		_fail("Expected null but was %s" % str(actual), message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.Not.Null`.
func nu_not_null(actual: Variant, message: String = "") -> void:
	if actual == null:
		_fail("Expected a value but was null", message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.Empty` (empty string, array or dictionary).
func nu_empty(actual: Variant, message: String = "") -> void:
	if actual == null or actual.size() != 0:
		_fail("Expected empty but was %s" % str(actual), message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.Not.Empty`.
func nu_not_empty(actual: Variant, message: String = "") -> void:
	if actual == null or actual.size() == 0:
		_fail("Expected not empty", message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.Zero`.
func nu_zero(actual: Variant, message: String = "") -> void:
	nu_equal(actual, 0, message)


## NUnit `Is.GreaterThan(expected)`.
func nu_greater(actual: Variant, expected: Variant, message: String = "") -> void:
	if not (actual > expected):
		_fail("Expected greater than %s but was %s" % [str(expected), str(actual)], message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.GreaterThanOrEqualTo(expected)`.
func nu_greater_or_equal(actual: Variant, expected: Variant, message: String = "") -> void:
	if not (actual >= expected):
		_fail("Expected at least %s but was %s" % [str(expected), str(actual)], message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.LessThan(expected)`.
func nu_less(actual: Variant, expected: Variant, message: String = "") -> void:
	if not (actual < expected):
		_fail("Expected less than %s but was %s" % [str(expected), str(actual)], message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.LessThanOrEqualTo(expected)`.
func nu_less_or_equal(actual: Variant, expected: Variant, message: String = "") -> void:
	if not (actual <= expected):
		_fail("Expected at most %s but was %s" % [str(expected), str(actual)], message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.InRange(low, high)`.
func nu_in_range(actual: Variant, low: Variant, high: Variant, message: String = "") -> void:
	if actual < low or actual > high:
		_fail("Expected %s to be within %s..%s" % [str(actual), str(low), str(high)], message)
	else:
		assert_bool(true).is_true()


## NUnit `Does.Contain(item)`: substring for strings, membership for arrays, key for dictionaries.
func nu_contains(actual: Variant, item: Variant, message: String = "") -> void:
	var found := false
	if actual is String:
		found = str(item) in actual
	elif actual is Dictionary:
		found = actual.has(item)
	elif actual != null:
		found = false
		for entry in actual:
			if _same(entry, item):
				found = true
				break
	if not found:
		_fail("Expected %s to contain %s" % [str(actual), str(item)], message)
	else:
		assert_bool(true).is_true()


## NUnit `Does.StartWith(prefix)`.
func nu_starts_with(actual: String, prefix: String, message: String = "") -> void:
	if not actual.begins_with(prefix):
		_fail("Expected \"%s\" to start with \"%s\"" % [actual, prefix], message)
	else:
		assert_bool(true).is_true()


## NUnit `Does.EndWith(suffix)`.
func nu_ends_with(actual: String, suffix: String, message: String = "") -> void:
	if not actual.ends_with(suffix):
		_fail("Expected \"%s\" to end with \"%s\"" % [actual, suffix], message)
	else:
		assert_bool(true).is_true()


## NUnit `Has.Count.EqualTo(expected)`.
func nu_count(actual: Variant, expected: int, message: String = "") -> void:
	nu_equal(actual.size(), expected, message)


## NUnit `Is.Unique`: no two entries are equal.
func nu_unique(actual: Variant, message: String = "") -> void:
	var seen: Array = []
	for entry in actual:
		for other in seen:
			if _same(entry, other):
				_fail("Expected unique entries but %s appears twice" % str(entry), message)
				return
		seen.append(entry)
	assert_bool(true).is_true()


## NUnit `Is.EquivalentTo(expected)`: same entries in any order.
func nu_equivalent(actual: Variant, expected: Variant, message: String = "") -> void:
	var remaining: Array = []
	for entry in expected:
		remaining.append(entry)
	var ok: bool = actual.size() == remaining.size()
	if ok:
		for entry in actual:
			var index := -1
			for i in remaining.size():
				if _same(entry, remaining[i]):
					index = i
					break
			if index < 0:
				ok = false
				break
			remaining.remove_at(index)
	if not ok:
		_fail("Expected %s to have the same entries as %s" % [str(actual), str(expected)], message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.SupersetOf(expected)`: every expected entry is present.
func nu_superset(actual: Variant, expected: Variant, message: String = "") -> void:
	for entry in expected:
		var found := false
		for other in actual:
			if _same(entry, other):
				found = true
				break
		if not found:
			_fail("Expected %s to contain %s" % [str(actual), str(entry)], message)
			return
	assert_bool(true).is_true()


## NUnit `Is.SameAs(expected)`: the same object.
func nu_same(actual: Variant, expected: Variant, message: String = "") -> void:
	if actual != expected:
		_fail("Expected the same object", message)
	else:
		assert_bool(true).is_true()


## NUnit `Is.All.EqualTo(expected)`: every entry equals [param expected].
func nu_all_equal(actual: Variant, expected: Variant, message: String = "") -> void:
	for entry in actual:
		if not _same(entry, expected):
			_fail("Expected every entry to equal %s but found %s" % [str(expected), str(entry)], message)
			return
	assert_bool(true).is_true()
