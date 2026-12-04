using GoldenCoop.Core;
using UnityEditor;
using UnityEngine;

namespace GoldenCoop.EditorTools
{
    /// <summary>Edit BigDouble fields as text: "1500", "2.5e6", "1e300". Shows the idle-formatted value alongside.</summary>
    [CustomPropertyDrawer(typeof(BigDouble))]
    public sealed class BigDoublePropertyDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var mantissa = property.FindPropertyRelative("mantissa");
            var exponent = property.FindPropertyRelative("exponent");
            var value = BigDouble.FromMantissaExponent(mantissa.doubleValue, exponent.longValue);

            EditorGUI.BeginProperty(position, label, property);
            var fieldRect = EditorGUI.PrefixLabel(position, label);
            var textRect = new Rect(fieldRect.x, fieldRect.y, fieldRect.width * 0.62f, fieldRect.height);
            var previewRect = new Rect(textRect.xMax + 4, fieldRect.y, fieldRect.width - textRect.width - 4, fieldRect.height);

            string current = value.Exponent < 15 && value.Exponent > -5
                ? value.ToDouble().ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                : value.ToRoundTripString();
            EditorGUI.BeginChangeCheck();
            string edited = EditorGUI.DelayedTextField(textRect, current);
            if (EditorGUI.EndChangeCheck() && BigDouble.TryParse(edited, out var parsed) && !parsed.IsNaN)
            {
                mantissa.doubleValue = parsed.Mantissa;
                exponent.longValue = parsed.Exponent;
            }
            EditorGUI.LabelField(previewRect, BigDoubleFormatter.Format(value), EditorStyles.miniLabel);
            EditorGUI.EndProperty();
        }
    }
}
