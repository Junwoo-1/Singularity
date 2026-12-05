using UnityEngine;

namespace StarForger.Core
{
    /// <summary>
    /// 모바일 세로 화면(9:16 기준)에서 기기 해상도 비율이 달라져도
    /// 설정한 가로 월드 폭이 항상 유지되도록 카메라의 orthographicSize를 자동 보정합니다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraViewportFitter : MonoBehaviour
    {
        [Header("뷰포트 설정")]
        [Tooltip("화면 가로 전체에 표시할 월드 단위 폭 (9:16 ~ 20:9 세로 화면 줌아웃 기본값: 10)")]
        [SerializeField, Min(0.1f)] private float _targetWorldWidth = 10f;

        private Camera _camera;
        private int _lastPixelWidth;
        private int _lastPixelHeight;
        private float _dynamicWidthMultiplier = 1f;

        /// <summary>현재 적용 중인 동적 가로 폭 배율 (EllipticalOrbit 원일점 시 HUD 침범 방지용 미세 줌아웃)</summary>
        public float DynamicWidthMultiplier => _dynamicWidthMultiplier;

        /// <summary>
        /// 궤도 카메라(EllipticalOrbit)가 원일점에서 미세 줌 보정을 적용할 때 호출합니다. (Zero-GC)
        /// </summary>
        public void SetDynamicWidthMultiplier(float multiplier)
        {
            float clamped = Mathf.Clamp(multiplier, 0.9f, 1.35f);
            if (Mathf.Approximately(_dynamicWidthMultiplier, clamped))
            {
                return;
            }

            _dynamicWidthMultiplier = clamped;
            ApplyViewportFit();
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            ApplyViewportFit();
        }

        private void LateUpdate()
        {
            if (_camera == null)
            {
                return;
            }

            int width = _camera.pixelWidth;
            int height = _camera.pixelHeight;
            if (width != _lastPixelWidth || height != _lastPixelHeight)
            {
                ApplyViewportFit();
            }
        }

        /// <summary>
        /// 현재 카메라 종횡비에 맞춰 orthographicSize를 재계산해 적용합니다.
        /// </summary>
        public void ApplyViewportFit()
        {
            if (_camera == null)
            {
                return;
            }

            if (!_camera.orthographic)
            {
                _camera.orthographic = true;
            }

            _lastPixelWidth = _camera.pixelWidth;
            _lastPixelHeight = _camera.pixelHeight;

            float aspect = _lastPixelHeight > 0
                ? (float)_lastPixelWidth / _lastPixelHeight
                : (float)Screen.width / Mathf.Max(1, Screen.height);

            if (aspect <= Mathf.Epsilon)
            {
                return;
            }

            // 가로 월드 폭 = 2 * orthographicSize * aspect
            _camera.orthographicSize = (_targetWorldWidth * _dynamicWidthMultiplier) / (2f * aspect);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _targetWorldWidth = Mathf.Max(0.1f, _targetWorldWidth);

            if (Application.isPlaying && _camera != null)
            {
                ApplyViewportFit();
            }
        }
#endif
    }
}
