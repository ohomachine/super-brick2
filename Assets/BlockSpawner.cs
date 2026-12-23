using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class BlockSpawner : MonoBehaviour
{
    public GameObject prefab;
    public int count = 10000;
    public float slope = 0.6f;     // 大きいほど尖った山
    public float roughness = 5f;   // 大きいほど歪な山

    void Start()
    {
        // ブロックを置ける場所を作る
        var points = new List<Vector3>();
        for (int y = 0; y < 40; y++)
        {
            for (int x = -60; x <= 60; x++)
            {
                for (int z = -24; z <= 24; z++)
                {
                    points.Add(new Vector3(
                        x * 0.32f, y * 0.4f + 0.2f, z * 0.8f));
                }
            }
        }

        // 歪ませながら、低くて中心に近い順に選ぶ
        float seed = Random.Range(0f, 100f);
        var mound = points
            .OrderBy(p => Score(p, seed))
            .Take(count);

        foreach (var p in mound)
        {
            // 位置と向きを少しずらす
            var jitter = new Vector3(
                Random.Range(-0.08f, 0.08f),
                0f,
                Random.Range(-0.12f, 0.12f));
            var rotation = Quaternion.Euler(
                0f, Random.Range(-20f, 20f), 0f);

            var block = Instantiate(
                prefab,
                transform.position + p + jitter,
                rotation,
                transform);

            if (block.TryGetComponent<Rigidbody>(out var rb))
                rb.isKinematic = true;
            if (block.TryGetComponent<MeshRenderer>(out var mr))
                mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    float Score(Vector3 p, float seed)
    {
        float distance = new Vector2(p.x * 0.8f, p.z * 1.3f).magnitude;
        float noise = Mathf.PerlinNoise(
            p.x * 0.25f + seed,
            p.z * 0.25f + seed);

        return p.y + slope * distance - noise * roughness;
    }
}