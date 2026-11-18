using Oculus.Interaction;
using UnityEngine;

/// <summary>
/// One-grab transformer for a chess piece. While held, the piece slides over the
/// board at a small hover height and can't leave the 8x8 squares; on release it
/// snaps to the nearest square (or back where it came from if the puzzle rejects the move).
/// </summary>
public class ChessPiece : MonoBehaviour, ITransformer
{
    [SerializeField] private ChessPuzzle _puzzle;
    [Tooltip("How high the piece floats above the board while held, in ChessSet-local units.")]
    [SerializeField] private float _liftHeight = 3f;
    [Tooltip("Interactables to disable when the puzzle locks.")]
    [SerializeField] private Behaviour[] _interactables;

    private IGrabbable _grabbable;
    private Vector3 _grabOffset;
    private Vector2Int _fromSquare;
    private float _restY;

    public void Initialize(IGrabbable grabbable)
    {
        _grabbable = grabbable;
        _restY = transform.localPosition.y;
    }

    public void BeginTransform()
    {
        _fromSquare = _puzzle.LocalToSquare(transform.localPosition);
        _grabOffset = transform.localPosition - GrabPointLocal();
    }

    public void UpdateTransform()
    {
        Vector3 target = GrabPointLocal() + _grabOffset;
        target.x = Mathf.Clamp(target.x, _puzzle.MinCenter, _puzzle.MaxCenter);
        target.z = Mathf.Clamp(target.z, _puzzle.MinCenter, _puzzle.MaxCenter);
        target.y = _restY + _liftHeight;
        transform.localPosition = target;
    }

    public void EndTransform()
    {
        Vector2Int to = _puzzle.LocalToSquare(transform.localPosition);
        Vector2Int settled = _puzzle.RequestMove(this, _fromSquare, to);
        transform.localPosition = _puzzle.SquareToLocal(settled, _restY);
    }

    public void Lock()
    {
        foreach (var interactable in _interactables)
        {
            if (interactable != null) interactable.enabled = false;
        }
    }

    private Vector3 GrabPointLocal()
    {
        return transform.parent.InverseTransformPoint(_grabbable.GrabPoints[0].position);
    }
}
