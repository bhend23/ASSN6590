using TMPro;
using UnityEngine;

/// <summary>
/// Bends a TextMeshPro text around a vertical cylinder, so it can be written on something round,
/// such as the side of the fountain basin. Edit the text as normal; the bend is reapplied
/// whenever it changes.
///
/// The cylinder's axis is straight behind the text (on the side away from the reader), Radius
/// away. Set Radius to the distance from the text to the centre of the round object.
/// </summary>
[ExecuteAlways, RequireComponent(typeof(TMP_Text))]
public class CurvedText : MonoBehaviour
{
    [Tooltip("Distance from the text to the centre of the round surface, in this object's parent units.")]
    [SerializeField, Min(0.05f)] private float _radius = 1f;

    private TMP_Text _text;

    private void OnEnable()
    {
        _text = GetComponent<TMP_Text>();
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
        _text.ForceMeshUpdate();
    }

    private void OnDisable()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
        if (_text != null) _text.ForceMeshUpdate();
    }

    private void OnValidate()
    {
        if (_text != null && isActiveAndEnabled) _text.havePropertiesChanged = true;
    }

    // TextMeshPro raises this right after it rebuilds the mesh, so the bend is applied on top of
    // the fresh, flat layout every time.
    private void OnTextChanged(Object changed)
    {
        if (changed == _text) Bend();
    }

    private void Bend()
    {
        // Radius is in parent units; convert to the text's own units in case it is scaled.
        float r = _radius / Mathf.Max(0.0001f, Mathf.Abs(transform.localScale.x));
        var info = _text.textInfo;
        for (int m = 0; m < info.meshInfo.Length; m++)
        {
            var verts = info.meshInfo[m].vertices;
            if (verts == null) continue;
            for (int i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                float a = v.x / r;
                float rr = r - v.z;
                verts[i] = new Vector3(Mathf.Sin(a) * rr, v.y, r - Mathf.Cos(a) * rr);
            }
        }
        _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }
}
