using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Fixed framing camera: 640 x 360 u single screen (orthographic size 180), vertical position
    /// locked to y = 138 so design y = 180 sits in the middle and the ground line stays at the
    /// bottom, horizontal position clamped to the room. No zoom, because the art direction forbids
    /// fractional scaling.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public const float HalfHeight = ArtSpec.CanvasH * 0.5f;
        public const float HalfWidth = ArtSpec.CanvasW * 0.5f;
        public const float CenterY = 138f; // design y = 180 (318 - 180)

        public Camera Cam { get; private set; }

        CinemachineVirtualCamera vcam;
        Transform followTarget;
        float minX;
        float maxX;
        float zoom = 1f;

        /// <summary>Screen shake amount in design units, fed from the simulation each frame.</summary>
        public float Shake;

        /// <summary>Boss fights pull back 10 % so the butcher's charge reads earlier.</summary>
        public const float BossZoom = 1.1f;

        public void Setup(Rect levelBounds, Color background, float camMinX, float camMaxX)
        {
            minX = camMinX;
            maxX = camMaxX;

            GameObject camGo = new GameObject("M1_Camera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = new Vector3((minX + maxX) * 0.5f, CenterY, -10f);

            Cam = camGo.AddComponent<Camera>();
            Cam.orthographic = true;
            Cam.orthographicSize = HalfHeight;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = background;
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 100f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();

            followTarget = new GameObject("M1_CameraFollow").transform;
            followTarget.SetParent(transform, false);
            followTarget.position = new Vector3((minX + maxX) * 0.5f, CenterY, 0f);

            GameObject vcamGo = new GameObject("M1_VirtualCamera");
            vcamGo.transform.SetParent(transform, false);
            vcam = vcamGo.AddComponent<CinemachineVirtualCamera>();
            vcam.Follow = followTarget;
            vcam.m_Priority = 20;

            LensSettings lens = vcam.m_Lens;
            lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            lens.OrthographicSize = HalfHeight;
            vcam.m_Lens = lens;

            CinemachineFramingTransposer framing = vcam.AddCinemachineComponent<CinemachineFramingTransposer>();
            if (framing != null)
            {
                framing.m_XDamping = 9f;
                framing.m_YDamping = 0f;
                framing.m_CameraDistance = 10f;
                framing.m_DeadZoneWidth = 0f;
                framing.m_DeadZoneHeight = 0f;
            }
        }

        /// <summary>Re-clamps an existing rig to a new stage without rebuilding the camera.</summary>
        public void Configure(float camMinX, float camMaxX)
        {
            minX = camMinX;
            maxX = camMaxX;
            zoom = 1f;

            if (followTarget != null)
            {
                Vector3 p = followTarget.position;
                p.x = Mathf.Clamp(p.x, minX, maxX);
                p.y = CenterY;
                followTarget.position = p;
            }

            if (Cam != null)
            {
                Vector3 p = Cam.transform.position;
                p.x = Mathf.Clamp(p.x, minX, maxX);
                p.y = CenterY;
                Cam.transform.position = p;
            }
        }

        public void UpdateFollow(List<SimPlayer> players, float dt, float alpha, bool bossActive)
        {
            if (Cam == null || followTarget == null || players == null || players.Count == 0)
            {
                return;
            }

            float sum = 0f;
            float minPlayerX = float.MaxValue;
            float maxPlayerX = float.MinValue;
            for (int i = 0; i < players.Count; i++)
            {
                Vector2 p = Vector2.Lerp(players[i].PrevPos, players[i].Pos, alpha);
                sum += p.x;
                minPlayerX = Mathf.Min(minPlayerX, p.x);
                maxPlayerX = Mathf.Max(maxPlayerX, p.x);
            }

            float mid = sum / players.Count;
            float x = Mathf.Clamp(mid, minX, maxX);

            // Keep both co-op players on screen when they split up, without touching the pixel scale.
            float spread = (maxPlayerX - minPlayerX) * 0.5f;
            if (spread > HalfWidth * 0.55f)
            {
                x = Mathf.Clamp((minPlayerX + maxPlayerX) * 0.5f, minX, maxX);
            }

            float targetZoom = bossActive ? BossZoom : 1f;
            zoom = Mathf.MoveTowards(zoom, targetZoom, dt * 0.5f);
            float extra = HalfWidth * (zoom - 1f);
            x = Mathf.Clamp(x, minX + extra, maxX - extra);

            Vector3 target = followTarget.position;
            target.x = x;
            target.y = CenterY;

            if (Shake > 0f)
            {
                float amp = Mathf.Clamp01(Shake * 3f) * 6f;
                target.x += Mathf.Sin(Time.time * 92f) * amp;
                target.y += Mathf.Cos(Time.time * 117f) * amp * 0.6f;
            }

            followTarget.position = target;

            float size = HalfHeight * zoom;
            LensSettings lens = vcam.m_Lens;
            if (Mathf.Abs(lens.OrthographicSize - size) > 0.001f)
            {
                lens.OrthographicSize = size;
                vcam.m_Lens = lens;
            }
        }

        /// <summary>Camera centre in world space, used by screen space FX.</summary>
        public Vector2 Center
        {
            get
            {
                if (Cam == null)
                {
                    return new Vector2((minX + maxX) * 0.5f, CenterY);
                }

                Vector3 p = Cam.transform.position;
                return new Vector2(p.x, p.y);
            }
        }
    }
}
