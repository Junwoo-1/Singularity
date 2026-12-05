using System.Diagnostics;

namespace StarForger.Core
{
    /// <summary>
    /// 릴리즈(Android/iOS) 빌드에서 불필요한 Debug.Log 호출 및 문자열 할당을 컴파일 단계에서 완전히 제거하는
    /// 에디터 전용 조건부 로거 헬퍼입니다. (치명적 방어용 LogWarning/LogError는 기존 UnityEngine.Debug 유지)
    /// </summary>
    public static class StarForgerLogger
    {
        [Conditional("UNITY_EDITOR")]
        public static void Log(string message)
        {
            UnityEngine.Debug.Log(message);
        }

        [Conditional("UNITY_EDITOR")]
        public static void Log(string message, UnityEngine.Object context)
        {
            UnityEngine.Debug.Log(message, context);
        }
    }
}
