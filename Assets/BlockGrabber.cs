using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// プレイヤーに付ける。
/// 左クリック: 拾う（わきへ）／目の前に持っているブロックを置く
/// 右クリック: わきから1個出す／目の前のブロックをわきに戻す
/// R: 持ち出し中のブロックを90度回転
/// </summary>
public class BlockGrabber : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float holdDistance = 2.5f;
    [SerializeField] private float followSpeed = 15f;
    [SerializeField] private float maxSpeed = 20f;

    [Header("わきに抱える位置")]
    [Tooltip("プレイヤー基準のローカル座標。Yは一番下のブロックの底の高さ")]
    [SerializeField] private Vector3 carryOffset = new Vector3(0.6f, 0.3f, 0.2f);
    [SerializeField] private float carryGap = 0.01f;

    private PlayerProgress progress;
    private PlayerStats stats;
    private Transform carryRoot;
    private readonly List<Grabbable> carried = new List<Grabbable>(); // わきのブロック（下から順）

    private Grabbable held;         // 目の前に持ち出しているブロック
    private Grabbable hovered;      // 視線の先にある掴めるブロック（枠線表示中）
    private GhostBlock candidate;
    private Quaternion rotOffset;
    private Collider[] playerColliders;
    private Collider[] heldColliders;

    private int Total => carried.Count + (held != null ? 1 : 0);

    private void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        playerColliders = GetComponentsInChildren<Collider>();

        progress = GetComponent<PlayerProgress>();
        if (progress == null) progress = gameObject.AddComponent<PlayerProgress>();
        stats = GetComponent<PlayerStats>();
        if (stats == null) stats = gameObject.AddComponent<PlayerStats>();

        carryRoot = new GameObject("CarryRoot").transform;
        carryRoot.SetParent(transform, false);
        LayoutCarried();
    }

    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            SetHovered(null);
            return;
        }

        // 何も持ち出していなくて、持てる数に空きがあるときだけ、掴めるブロックに枠線を出す
        bool canPickUp = held == null && Total < stats.CarryCapacity;
        SetHovered(canPickUp ? FindGrabbable() : null);

        if (Input.GetMouseButtonDown(0))
        {
            if (held != null) Release();
            else if (canPickUp)
            {
                var g = FindGrabbable();
                if (g != null) PickUp(g);
            }
        }

        if (Input.GetMouseButtonDown(1))
        {
            if (held != null) Stow();
            else TakeOut();
        }

        if (held != null)
        {
            if (Input.GetKeyDown(KeyCode.R))
                rotOffset = Quaternion.Euler(0f, 90f, 0f) * rotOffset;
            UpdateCandidate();
        }

        progress.CarriedCount = Total;
    }

    private void FixedUpdate()
    {
        if (held == null) return;

        // 目標位置へ速度で追従する（壁や床には衝突して止まる）
        Rigidbody rb = held.Body;
        Vector3 target = cameraTransform.position + cameraTransform.forward * holdDistance;
        SetVelocity(rb, Vector3.ClampMagnitude((target - rb.position) * followSpeed, maxSpeed));

        rb.rotation = YawRotation() * rotOffset;
        rb.angularVelocity = Vector3.zero;
    }

    // ---------- 掴む対象 ----------

    /// <summary>視線の先にある掴めるブロックを返す（なければnull）</summary>
    private Grabbable FindGrabbable()
    {
        if (!Physics.Raycast(cameraTransform.position, cameraTransform.forward, out RaycastHit hit,
        stats.ReachDistance, ~0, QueryTriggerInteraction.Ignore)) return null;

        var g = hit.collider.GetComponentInParent<Grabbable>(); // 地面などは null
        if (g == null || g.Locked) return null;                 // 設置済みのブロックは掴めない
        return g;
    }

    private void SetHovered(Grabbable g)
    {
        if (hovered == g) return;
        if (hovered != null) hovered.SetHighlighted(false);
        hovered = g;
        if (hovered != null) hovered.SetHighlighted(true);
    }

    // ---------- わきに抱える ----------

    private void PickUp(Grabbable g)
    {
        SetHovered(null);

        // ゴーストに設置済みのものなら、ゴーストを空きに戻す
        if (g.SnappedGhost != null)
        {
            g.SnappedGhost.Vacate();
            g.SnappedGhost = null;
        }

        AddToCarry(g);
    }

    /// <summary>ブロックを物理と衝突から外して、わきの積み山に加える</summary>
    private void AddToCarry(Grabbable g)
    {
        Rigidbody rb = g.Body;
        if (!rb.isKinematic)
        {
            SetVelocity(rb, Vector3.zero);
            rb.angularVelocity = Vector3.zero;
        }
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.None; // 親（プレイヤー）に追従させるため
        rb.isKinematic = true;

        // ほかのブロックや地形と干渉しないよう、衝突を切る
        foreach (var c in g.GetComponentsInChildren<Collider>()) c.enabled = false;

        g.transform.SetParent(carryRoot, true);
        carried.Add(g);
        LayoutCarried();
    }

    /// <summary>わきの積み山の、一番上のブロックを目の前に出す</summary>
    private void TakeOut()
    {
        if (carried.Count == 0) return;

        Grabbable g = carried[carried.Count - 1];
        carried.RemoveAt(carried.Count - 1);

        g.transform.SetParent(null, true);
        foreach (var c in g.GetComponentsInChildren<Collider>()) c.enabled = true;

        // 瞬時に目の前へ
        Vector3 pos = cameraTransform.position + cameraTransform.forward * holdDistance;
        g.transform.SetPositionAndRotation(pos, YawRotation());

        Rigidbody rb = g.Body;
        rb.isKinematic = false;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.position = pos;
        rb.rotation = YawRotation();
        Physics.SyncTransforms();

        rotOffset = Quaternion.identity;
        held = g;

        // 持ち出している間はプレイヤーと衝突させない
        heldColliders = g.GetComponentsInChildren<Collider>();
        SetIgnorePlayerCollision(true);

        LayoutCarried();
    }

    /// <summary>目の前に持ち出しているブロックを、わきに戻す</summary>
    private void Stow()
    {
        Grabbable g = held;

        if (candidate != null)
        {
            candidate.SetHighlight(false);
            candidate = null;
        }

        SetIgnorePlayerCollision(false);
        heldColliders = null;
        held = null;

        AddToCarry(g);
    }

    /// <summary>わきのブロックを、下から順に積み重ねて並べ直す</summary>
    private void LayoutCarried()
    {
        carryRoot.localPosition = carryOffset;
        carryRoot.localRotation = Quaternion.identity;

        float y = 0f;
        foreach (var g in carried)
        {
            float h = BlockHeight(g);
            g.transform.localPosition = new Vector3(0f, y + h * 0.5f, 0f);
            g.transform.localRotation = Quaternion.identity;
            y += h + carryGap;
        }
    }

    private static float BlockHeight(Grabbable g)
    {
        var box = g.GetComponent<BoxCollider>();
        return box != null ? box.size.y * g.transform.lossyScale.y : 0.4f;
    }

    // ---------- 置く ----------

    private void Release()
    {
        Grabbable g = held;
        Rigidbody rb = g.Body;

        SetIgnorePlayerCollision(false);
        SetVelocity(rb, Vector3.zero);
        rb.angularVelocity = Vector3.zero;

        if (candidate != null)
        {
            // 正しい位置に設置（固定）
            candidate.SetHighlight(false);
            g.transform.SetPositionAndRotation(candidate.transform.position, candidate.transform.rotation);
            rb.isKinematic = true;
            g.Locked = true;                 // これ以降は掴めない
            candidate.Occupy(g);
            g.SnappedGhost = candidate;
            progress.AddBlockPoints();       // ポイント獲得
        }
        else
        {
            // 普通に置く（重力で落下して、宙には残らない）
            rb.useGravity = true;
        }

        held = null;
        candidate = null;
        heldColliders = null;
    }

    /// <summary>設置できる最寄りのゴーストを探して緑にする</summary>
    private void UpdateCandidate()
    {
        GhostBlock best = null;
        float bestSqr = float.MaxValue;

        foreach (var gb in GhostBlock.All)
        {
            if (!gb.CanAccept(held) || !gb.HasSupport(held)) continue;
            float sqr = (held.transform.position - gb.transform.position).sqrMagnitude;
            if (sqr < bestSqr) { bestSqr = sqr; best = gb; }
        }

        if (best != candidate)
        {
            if (candidate != null) candidate.SetHighlight(false);
            candidate = best;
            if (candidate != null) candidate.SetHighlight(true);
        }
    }

    private Quaternion YawRotation() => Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

    private void SetIgnorePlayerCollision(bool ignore)
    {
        foreach (var p in playerColliders)
            foreach (var h in heldColliders)
                Physics.IgnoreCollision(p, h, ignore);
    }

    private static void SetVelocity(Rigidbody rb, Vector3 v)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }
}