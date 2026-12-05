using StarForger.Core;
using UnityEngine;

namespace StarForger.Gameplay
{
    /// <summary>
    /// SlingshotController — 탄도 계산 단일 진실 공급원(CalculateLaunchVelocity),
    /// 좌·우 측면 발사각 클램핑(32°~105°), 당김 장력 색상 평가 및 카메라 회전 기준 스크린 드래그 투영 전담 partial입니다.
    /// </summary>
    public partial class SlingshotController
    {
        /// <summary>
        /// [단일 진실 공급원] 드래그 당김 벡터를 최종 발사 속도(Vector2)로 변환합니다.
        /// 최대 힘 제한과 거듭제곱 세분화 커브(_dragPowerExponent)를 적용합니다.
        /// </summary>
        public Vector2 CalculateLaunchVelocity(Vector2 pullVector)
        {
            return CalculateLaunchVelocity(pullVector, out _);
        }

        /// <summary>
        /// [단일 진실 공급원] 드래그 당김 벡터를 최종 발사 속도(Vector2)와 정규화 파워(0~1)로 변환합니다.
        /// 좌·우 측면 발사각 제한(중앙 직사 금지 클램핑)을 단일 처리해 TrajectoryPredictor와 실제 발사체가 100% 동일한 결과를 공유합니다.
        /// </summary>
        public Vector2 CalculateLaunchVelocity(Vector2 pullVector, out float normalizedPower)
        {
            _isLaunchAngleClamped = false;
            _clampedSideSign = 0;

            float dragDistance = pullVector.magnitude;
            if (dragDistance < _minDragDistance)
            {
                normalizedPower = 0f;
                return Vector2.zero;
            }

            float clampedDistance = Mathf.Min(dragDistance, _maxDragDistance);
            float dragRange = Mathf.Max(0.01f, _maxDragDistance - _minDragDistance);
            normalizedPower = Mathf.Clamp01((clampedDistance - _minDragDistance) / dragRange);

            float curvedT = Mathf.Pow(normalizedPower, _dragPowerExponent);
            float launchSpeed = Mathf.Lerp(_minLaunchSpeed, MaxLaunchSpeed, curvedT);
            Vector2 launchDirection = pullVector / dragDistance;

            if (_restrictDirectStarLaunch && _minAngleFromStarDirDeg > 0.1f)
            {
                launchDirection = ClampLaunchDirectionToSideSectors(launchDirection);
            }

            return launchDirection * launchSpeed;
        }

        /// <summary>
        /// 정규화된 당김 세기(0~1)에 따라 하늘색(약) → 노란색(중) → 주황/붉은색(최대) 색상을 계산합니다.
        /// </summary>
        public Color EvaluatePowerColor(float normalizedPower)
        {
            float t = Mathf.Clamp01(normalizedPower);
            if (t <= 0.5f)
            {
                return Color.Lerp(_weakPowerColor, _midPowerColor, t * 2f);
            }

            return Color.Lerp(_midPowerColor, _maxPowerColor, (t - 0.5f) * 2f);
        }

        private Vector2 ClampLaunchDirectionToSideSectors(Vector2 rawDirection)
        {
            Vector2 toStar = ResolveOrbitCenter2D() - LaunchPosition;
            if (toStar.sqrMagnitude <= 1e-6f)
            {
                return rawDirection;
            }

            Vector2 toStarDir = toStar.normalized;
            float signedAngle = Vector2.SignedAngle(toStarDir, rawDirection);

            // 금지 구역 중앙(±_angleClampHysteresisDeg)에서 좌/우 방향이 튀지 않도록 직전 방향 유지
            if (signedAngle > _angleClampHysteresisDeg)
            {
                _lastAllowedSideSign = 1;
            }
            else if (signedAngle < -_angleClampHysteresisDeg)
            {
                _lastAllowedSideSign = -1;
            }

            float minDeg = Mathf.Clamp(_minAngleFromStarDirDeg, 0f, 80f);
            float maxDeg = Mathf.Clamp(_maxAngleFromStarDirDeg, minDeg + 5f, 165f);
            float absAngle = Mathf.Abs(signedAngle);

            if (absAngle < minDeg)
            {
                _isLaunchAngleClamped = true;
                _clampedSideSign = _lastAllowedSideSign;
                return GravitySimulator.RotateVector2(toStarDir, _lastAllowedSideSign * minDeg);
            }

            if (absAngle > maxDeg)
            {
                int side = signedAngle >= 0f ? 1 : -1;
                _lastAllowedSideSign = side;
                _isLaunchAngleClamped = true;
                _clampedSideSign = side;
                return GravitySimulator.RotateVector2(toStarDir, side * maxDeg);
            }

            return rawDirection;
        }

        private Vector2 CalculateWorldPullVector(Vector2 startScreenPos, Vector2 currentScreenPos)
        {
            if (_mainCamera != null && _mainCamera.orthographic)
            {
                if (_cameraTransform == null)
                {
                    _cameraTransform = _mainCamera.transform;
                }

                float screenHeight = Mathf.Max(1f, Screen.height);
                float worldUnitsPerPixel = (2f * _mainCamera.orthographicSize) / screenHeight;
                float dx = (startScreenPos.x - currentScreenPos.x) * worldUnitsPerPixel;
                float dy = (startScreenPos.y - currentScreenPos.y) * worldUnitsPerPixel;

                // 카메라가 FullOrbit/EllipticalOrbit으로 360° 회전 중이어도 아래로 당기면 항상 화면 위쪽(항성 방향)으로 발사되도록 투영
                Vector3 camRight = _cameraTransform.right;
                Vector3 camUp = _cameraTransform.up;
                return new Vector2(
                    (camRight.x * dx) + (camUp.x * dy),
                    (camRight.y * dx) + (camUp.y * dy));
            }

            return ScreenToWorld2D(startScreenPos) - ScreenToWorld2D(currentScreenPos);
        }

        private Vector2 ScreenToWorld2D(Vector2 screenPosition)
        {
            if (_cameraTransform == null)
            {
                _cameraTransform = _mainCamera.transform;
            }

            float planeDistance = Mathf.Abs(_cameraTransform.position.z);
            Vector3 screenPoint = new Vector3(screenPosition.x, screenPosition.y, planeDistance);
            Vector3 worldPoint = _mainCamera.ScreenToWorldPoint(screenPoint);
            return new Vector2(worldPoint.x, worldPoint.y);
        }
    }
}
