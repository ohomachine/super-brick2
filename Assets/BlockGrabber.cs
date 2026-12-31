using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// プレイヤーに付ける。
/// 左クリック: 拾う（わきへ）／目の前に持ち出しているブロックを置く／抱えたまま狙ったゴーストに置く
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

    [Header("狙って置く（抱えたまま左クリック）")]
    [Tooltip("視線がゴーストの中心からこの距離以内を通っていれば、そのゴーストを狙っているとみなす")]
    [SerializeField] private float aimRadius = 0.4f;

    [Header("一括設置（輪に沿って）")]
    [Tooltip("テスト用: スキルを取得していなくても一括設置を有効にする")]
    [SerializeField] private bool bulkAlwaysOn = false;
    [Tooltip("同じ段とみなす高さの差")]
    [SerializeField] private float bulkLayerTolerance = 0.1f;

    private GhostBlock[] ringSlots = new GhostBlock[0];

    [SerializeField] private bool debugBulk = false;

    private PlayerProgress progress;
    private PlayerStats stats;
    private Transform carryRoot;
    private readonly List<Grabbable> carried = new List<Grabbable>(); // わきのブロック（下から順）

    private Grabbable held;         // 目の前に持ち出しているブロック
    private Grabbable hovered;      // 視線の先にある掴めるブロック（枠線表示中）
    private GhostBlock candidate;   // 持ち出し中のブロックの設置先
    private Quaternion rotOffset;
    private Collider[] playerColliders;
    private Collider[] heldColliders;

    // 抱えたまま左クリックしたら置かれる予定のゴースト（先頭が、狙っているゴースト）
    private readonly List<GhostBlock> aimPlan = new List<GhostBlock>();
    private readonly List<GhostBlock> newPlan = new List<GhostBlock>();

    // ↓ orderBuf の行を消して、ここに入れる
    private readonly List<KeyValuePair<float, GhostBlock>> sideA = new List<KeyValuePair<float, GhostBlock>>();
    private readonly List<KeyValuePair<float, GhostBlock>> sideB = new List<KeyValuePair<float, GhostBlock>>();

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
            ClearAimPlan();
            return;
        }

        // 何も持ち出していなくて、持てる数に空きがあるときだけ、掴めるブロックに枠線を出す
        bool canPickUp = held == null && Total < stats.CarryCapacity;
        SetHovered(canPickUp ? FindGrabbable() : null);

        // 抱えているブロックがあれば、置かれる予定のゴーストをすべて緑にする
        UpdateAimPlan();

        if (Input.GetMouseButtonDown(0))
        {
            if (held != null)
            {
                Release();
            }
            else
            {
                Grabbable g = canPickUp ? FindGrabbable() : null;
                if (g != null) PickUp(g);
                else if (aimPlan.Count > 0) PlaceFromPlan();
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

        ClearAimPlan();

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

    // ---------- 抱えたまま狙って置く ----------

    /// <summary>置かれる予定のゴーストを求めて、緑にする（外れたものは元の色に戻す）</summary>
    private void UpdateAimPlan()
    {
        newPlan.Clear();
        if (held == null && carried.Count > 0)
        {
            GhostBlock first = FindAimedGhost();
            if (first != null) BuildPlan(first, newPlan);
        }

        foreach (var gb in aimPlan)
            if (gb != null && gb != candidate && !newPlan.Contains(gb)) gb.SetHighlight(false);
        foreach (var gb in newPlan)
            if (!aimPlan.Contains(gb)) gb.SetHighlight(true);

        aimPlan.Clear();
        aimPlan.AddRange(newPlan);
    }

    private void ClearAimPlan()
    {
        foreach (var gb in aimPlan)
            if (gb != null && gb != candidate) gb.SetHighlight(false);
        aimPlan.Clear();
    }

    /// <summary>視線が通っている、いちばん手前の「置けるゴースト」を返す（手が届く範囲のみ）</summary>
    private GhostBlock FindAimedGhost()
    {
        Grabbable top = carried[carried.Count - 1];

        Vector3 origin = cameraTransform.position;
        Vector3 dir = cameraTransform.forward;
        float maxDist = stats.ReachDistance + 0.5f;

        GhostBlock best = null;
        float bestAlong = float.MaxValue;

        foreach (var gb in GhostBlock.All)
        {
            Vector3 rel = gb.transform.position - origin;
            float along = Vector3.Dot(rel, dir);
            if (along < 0f || along > maxDist || along >= bestAlong) continue;
            if (Vector3.Cross(dir, rel).magnitude > aimRadius) continue;
            if (!gb.IsFree || !gb.HasSupport(top)) continue;

            best = gb;
            bestAlong = along;
        }
        return best;
    }

    /// <summary>
    /// 置く予定のゴーストの一覧を作る。先頭は狙ったゴースト。
    /// 一括設置が有効なら、同じ段の輪を、最初のゴーストから左右に、近い順に交互に進む。
    /// 置き済み・支えなしのゴーストに当たったら、その方向は止める。左右が出会ったら終わり。
    /// </summary>
    /// <summary>
    /// 置く予定のゴーストの一覧を作る。先頭は狙ったゴースト。
    /// 一括設置が有効なら、同じ段の輪を、最初のゴーストから左右に、1つずつ交互に進む。
    /// 置き済み・空白（ゴーストが出ていない）・支えなしの場所に当たったら、その方向は止める。
    /// </summary>
    private void BuildPlan(GhostBlock first, List<GhostBlock> plan)
    {
        plan.Add(first);

        Transform center = first.RingCenter;
        int n = first.CountInLayer;
        if (!(bulkAlwaysOn || stats.Has(StatKeys.BulkPlace)) || center == null || n < 2) return;

        // この段の輪の、番号ごとのゴースト。出ていない場所（下に支えがなくて非表示）は null ＝ 空白
        if (ringSlots.Length != n) ringSlots = new GhostBlock[n];
        else System.Array.Clear(ringSlots, 0, n);

        foreach (var gb in GhostBlock.All)
            if (gb.RingCenter == center && gb.Layer == first.Layer && gb.IndexInLayer < n)
                ringSlots[gb.IndexInLayer] = gb;

        // 右（番号が増える向き）と左（減る向き）に、1つずつ交互に進む
        Grabbable top = carried[carried.Count - 1];
        bool log = debugBulk && Input.GetMouseButtonDown(0);
        int fi = first.IndexInLayer;
        int r = 1, l = 1;
        int remaining = n - 1;               // 最初のゴースト以外の数。左右が出会ったら0になる
        bool rightOpen = true, leftOpen = true;

        while (plan.Count < carried.Count && remaining > 0 && (rightOpen || leftOpen))
        {
            if (rightOpen)
            {
                rightOpen = TryAdd(ringSlots[(fi + r) % n], plan, top, log);
                if (rightOpen) { r++; remaining--; }
            }
            if (plan.Count >= carried.Count || remaining <= 0) break;

            if (leftOpen)
            {
                leftOpen = TryAdd(ringSlots[((fi - l) % n + n) % n], plan, top, log);
                if (leftOpen) { l++; remaining--; }
            }
        }

        if (log) Debug.Log($"一括設置: 計画 {plan.Count} 個 / 抱えている {carried.Count} 個（この段のゴースト {n} 個）");
    }

    /// <summary>置けるなら計画に加える。置けない（空白・置き済み・支えなし）なら、その方向は終わり</summary>
    private static bool TryAdd(GhostBlock gb, List<GhostBlock> plan, Grabbable top, bool log)
    {
        if (gb == null)
        {
            if (log) Debug.Log("一括設置: 空白（ゴーストが出ていない場所）で止まりました");
            return false;
        }
        if (!gb.IsFree)
        {
            if (log) Debug.Log("一括設置: 置き済みの場所で止まりました");
            return false;
        }
        if (!gb.HasSupport(top))
        {
            if (log) Debug.Log($"一括設置: 下に支えがなくて止まりました（高さ {gb.transform.position.y:F2}）");
            return false;
        }

        plan.Add(gb);
        return true;
    }

    /// <summary>緑のゴーストすべてに、わきのブロックを置く</summary>
    private void PlaceFromPlan()
    {
        var plan = new List<GhostBlock>(aimPlan);
        ClearAimPlan();

        foreach (var gb in plan)
        {
            if (carried.Count == 0) break;
            PlaceTopCarried(gb);
        }
    }

    /// <summary>わきの一番上のブロックを、そのゴーストの位置に固定する</summary>
    private void PlaceTopCarried(GhostBlock ghost)
    {
        Grabbable g = carried[carried.Count - 1];
        carried.RemoveAt(carried.Count - 1);

        g.transform.SetParent(null, true);
        foreach (var c in g.GetComponentsInChildren<Collider>()) c.enabled = true;
        g.transform.SetPositionAndRotation(ghost.transform.position, ghost.transform.rotation);

        Rigidbody rb = g.Body;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.isKinematic = true;

        g.Locked = true;                 // これ以降は掴めない
        ghost.SetHighlight(false);
        ghost.Occupy(g);
        g.SnappedGhost = ghost;
        progress.AddBlockPoints();       // ポイント獲得

        Physics.SyncTransforms();
        LayoutCarried();
    }

    // ---------- 持ち出して置く ----------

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

    // 画面中央の照準。通常は白、拾えるブロックを見ているときは黄、置く予定のゴーストを狙っているときは緑
    private void OnGUI()
    {
        if (Cursor.lockState != CursorLockMode.Locked || SkillTreeUI.IsOpen) return;

        Color c = aimPlan.Count > 0 ? new Color(0.4f, 1f, 0.4f)
                : hovered != null ? new Color(1f, 0.9f, 0.4f)
                : Color.white;

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        Color prev = GUI.color;

        GUI.color = Color.black;                                              // 見やすいように黒い縁
        GUI.DrawTexture(new Rect(cx - 3f, cy - 3f, 6f, 6f), Texture2D.whiteTexture);
        GUI.color = c;
        GUI.DrawTexture(new Rect(cx - 2f, cy - 2f, 4f, 4f), Texture2D.whiteTexture);

        GUI.color = prev;
    }
}