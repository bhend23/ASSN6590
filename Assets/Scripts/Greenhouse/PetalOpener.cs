using System.Collections;
using UnityEngine;

/// <summary>
/// Opens a flower's petals. Each entry in Petals is a hinge at the base of a petal that tilts
/// outwards around its local X: Closed Angle when shut (a bud), Open Angle when in full bloom.
/// GrowingPlant calls Open() when its Open Flower stage appears.
/// </summary>
public class PetalOpener : MonoBehaviour
{
    [Tooltip("Hinges at the base of each petal (rotate around local X).")]
    [SerializeField] private Transform[] _petals;
    [SerializeField] private float _closedAngle = 8f;
    [SerializeField] private float _openAngle = 72f;
    [Tooltip("Optional inner ring of petals, which opens less far than the outer ones.")]
    [SerializeField] private Transform[] _innerPetals;
    [SerializeField] private float _innerClosedAngle = 4f;
    [SerializeField] private float _innerOpenAngle = 40f;
    [SerializeField] private float _openSeconds = 2f;
    [Tooltip("Optional glow (e.g. a point light in the flower's centre) that brightens as it opens.")]
    [SerializeField] private Light _glow;
    [Tooltip("Brightness of the glow when fully open.")]
    [SerializeField] private float _glowIntensity = 0.6f;

    public void SetOpen(float amount)
    {
        if (_glow != null) _glow.intensity = _glowIntensity * amount;
        Tilt(_petals, Mathf.Lerp(_closedAngle, _openAngle, amount));
        Tilt(_innerPetals, Mathf.Lerp(_innerClosedAngle, _innerOpenAngle, amount));
    }

    private static void Tilt(Transform[] hinges, float angle)
    {
        if (hinges == null) return;
        foreach (var p in hinges)
            if (p != null) p.localRotation = Quaternion.Euler(angle, 0f, 0f);
    }

    public IEnumerator Open()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _openSeconds))
        {
            SetOpen(Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        SetOpen(1f);
    }
}
