// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;                     // Func, Action 대리자 도구입니다.
using System.Collections.Generic; // Stack 보관함 도구입니다.
using UnityEngine;                // UnityEngine.Object 파괴 여부 확인 도구입니다.

// [23단계] 모바일 GC 스파이크와 프레임 드롭을 막기 위한 경량 제네릭 오브젝트 풀입니다.
// GameObject·Component 뿐 아니라 ProjView/VFX 래퍼 클래스까지 동일 구조로 Zero-GC 재사용합니다.
public sealed class SimpleObjectPool<T> where T : class
{
    private readonly Stack<T> inactive;   // 비활성 대기 중인 객체를 보관하는 스택입니다. (O(1) 꺼내기/반납)
    private readonly Func<T> factory;     // 풀이 비어 있을 때 새 객체를 만드는 생성 함수입니다.
    private readonly Action<T> onDestroy; // 풀 최대 용량 초과 또는 Clear 시 실제 파괴하는 정리 함수입니다.
    private readonly int maxSize;         // 모바일 메모리 폭주를 막는 풀 최대 보관 수입니다.

    // ===== 읽기 전용 상태 프로퍼티 =====
    public int InactiveCount { get { return inactive.Count; } }
    public int MaxSize { get { return maxSize; } }

    public SimpleObjectPool(Func<T> createFunc, Action<T> destroyFunc = null, int maxCapacity = 64, int initialCapacity = 16)
    {
        if (createFunc == null) throw new ArgumentNullException("createFunc");
        factory = createFunc;
        onDestroy = destroyFunc;
        maxSize = maxCapacity < 1 ? 1 : maxCapacity;
        int cap = initialCapacity < 1 ? 1 : (initialCapacity > maxSize ? maxSize : initialCapacity);
        inactive = new Stack<T>(cap);
    }

    // 씬 진입 시 지정한 개수만큼 미리 생성해 비활성 상태로 대기시킵니다. (전투 중 첫 스파이크 방지)
    public void Prewarm(int count)
    {
        int target = count > maxSize ? maxSize : count;
        while (inactive.Count < target)
        {
            T item = factory();
            if (item == null) break;
            inactive.Push(item);
        }
    }

    // 풀에서 객체 1개를 꺼냅니다. 대기 객체가 없으면 새로 생성합니다. (GC 0)
    public T Get()
    {
        while (inactive.Count > 0)
        {
            T item = inactive.Pop();
            if (item == null) continue;
            // UnityEngine.Object 가 외부 요인으로 이미 파괴된 경우 안전하게 건너뜁니다.
            UnityEngine.Object unityObj = item as UnityEngine.Object;
            if (unityObj != null || !(item is UnityEngine.Object))
            {
                return item;
            }
        }
        return factory();
    }

    // 사용이 끝난 객체를 풀로 반납합니다. 최대 용량을 초과하면 즉시 정리 함수를 호출합니다.
    public void Release(T item)
    {
        if (item == null) return;
        if (item is UnityEngine.Object)
        {
            UnityEngine.Object unityObj = item as UnityEngine.Object;
            if (unityObj == null) return;
        }

        if (inactive.Count < maxSize)
        {
            inactive.Push(item);
        }
        else if (onDestroy != null)
        {
            onDestroy(item);
        }
    }

    // 씬 이탈·종료 시 풀에 보관된 모든 객체를 정리하고 비웁니다.
    public void Clear()
    {
        while (inactive.Count > 0)
        {
            T item = inactive.Pop();
            if (item != null && onDestroy != null)
            {
                onDestroy(item);
            }
        }
    }
}
