using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Lives on the ChessSet root. Tracks which square every piece is on, validates
/// drops from grabbed ChessPieces, and locks the board once the winning move is made.
/// Coordinates are in ChessSet-local units (the set is imported at 1/120 scale).
/// </summary>
public class ChessPuzzle : MonoBehaviour
{
    [Header("Board geometry (ChessSet-local units)")]
    [SerializeField] private float _squareSize = 6f;
    [SerializeField] private float _a1Center = -21f;

    [Header("Solution")]
    [SerializeField] private ChessPiece _solutionPiece;
    [SerializeField] private string _solutionSquare = "f7";

    [Header("Feedback")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _solvedClip;
    public UnityEvent OnSolved;

    private readonly Dictionary<Vector2Int, Transform> _occupancy = new Dictionary<Vector2Int, Transform>();
    private readonly List<ChessPiece> _whitePieces = new List<ChessPiece>();

    public bool IsSolved { get; private set; }
    public float SquareSize => _squareSize;
    public float MinCenter => _a1Center;
    public float MaxCenter => _a1Center + 7 * _squareSize;

    private void Awake()
    {
        foreach (Transform child in transform)
        {
            if (child.GetComponent<MeshRenderer>() == null) continue; // skip the board group
            _occupancy[LocalToSquare(child.localPosition)] = child;
            var piece = child.GetComponent<ChessPiece>();
            if (piece != null) _whitePieces.Add(piece);
        }
    }

    public Vector2Int LocalToSquare(Vector3 local)
    {
        int file = Mathf.Clamp(Mathf.RoundToInt((local.x - _a1Center) / _squareSize), 0, 7);
        int rank = Mathf.Clamp(Mathf.RoundToInt((local.z - _a1Center) / _squareSize), 0, 7);
        return new Vector2Int(file, rank);
    }

    public Vector3 SquareToLocal(Vector2Int square, float y)
    {
        return new Vector3(_a1Center + square.x * _squareSize, y, _a1Center + square.y * _squareSize);
    }

    /// <summary>
    /// Called by a piece when it is released. Returns the square the piece should settle on:
    /// the requested one if the move is accepted, otherwise the square it came from.
    /// </summary>
    public Vector2Int RequestMove(ChessPiece piece, Vector2Int from, Vector2Int to)
    {
        if (IsSolved || from == to) return from;

        bool isSolution = piece == _solutionPiece && to == ParseSquare(_solutionSquare);
        if (_occupancy.TryGetValue(to, out var occupant) && occupant != null && !isSolution)
        {
            return from; // square taken: bounce back
        }

        if (occupant != null) occupant.gameObject.SetActive(false); // capture
        _occupancy.Remove(from);
        _occupancy[to] = piece.transform;

        if (isSolution) Solve();
        return to;
    }

    private void Solve()
    {
        IsSolved = true;
        foreach (var p in _whitePieces) p.Lock();
        if (_audioSource != null && _solvedClip != null) _audioSource.PlayOneShot(_solvedClip);
        OnSolved?.Invoke();
    }

    private static Vector2Int ParseSquare(string square)
    {
        return new Vector2Int(square[0] - 'a', square[1] - '1');
    }
}
