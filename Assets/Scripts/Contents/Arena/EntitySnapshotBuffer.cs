// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using UnityEngine; // Vector3, Mathf 등 유니티 기본 도구입니다.

// 원격 엔티티(상대 플레이어·몬스터·보스·투사체)의 서버 틱(server_tick)별 위치를
// 고정 크기 링 버퍼(Ring Buffer)에 보관하고, 지정된 렌더 틱(renderTick) 시점의 좌표를
// 선형 보간(Interpolation) 또는 제한 외삽(Bounded Extrapolation)으로 계산하는 경량 버퍼입니다.
// 생성 시 고정 배열을 1회만 할당하므로 매 프레임 GC 할당(new)이 0건입니다.
public sealed class EntitySnapshotBuffer
{
    // ===== 스냅샷 샘플 1칸의 구조체 (값 타입이므로 힙 할당이 없습니다) =====
    private struct SnapshotSample
    {
        public uint tick;    // 서버가 보내 준 RoomSnapshot.server_tick 값입니다.
        public Vector3 pos;  // 해당 틱에서의 월드 좌표입니다.
    }

    private readonly SnapshotSample[] samples; // 고정 크기 링 버퍼 배열입니다.
    private readonly int capacity;             // 버퍼 최대 칸 수입니다. (기본 16칸 = 20Hz 기준 0.8초)
    private int head;                          // 가장 오래된 샘플의 시작 인덱스입니다.
    private int count;                         // 현재 저장된 샘플 개수입니다.

    // ===== 읽기 전용 상태 프로퍼티 =====
    public bool HasSamples { get { return count > 0; } }
    public int Count { get { return count; } }
    public uint LatestTick { get { return count > 0 ? samples[(head + count - 1) % capacity].tick : 0u; } }
    public Vector3 LatestPos { get { return count > 0 ? samples[(head + count - 1) % capacity].pos : Vector3.zero; } }

    // 지정한 용량(최소 4칸)으로 링 버퍼를 1회 생성합니다.
    public EntitySnapshotBuffer(int bufferCapacity = 16)
    {
        capacity = bufferCapacity < 4 ? 4 : bufferCapacity;
        samples = new SnapshotSample[capacity];
        head = 0;
        count = 0;
    }

    // 버퍼를 완전히 비웁니다. (재접속 초기화 등)
    public void Clear()
    {
        head = 0;
        count = 0;
    }

    // 강제 스냅(재접속·부활·순간이동) 시 과거 궤적을 모두 버리고 새 기준점 1개만 기록합니다.
    public void ResetTo(uint tick, Vector3 pos)
    {
        head = 0;
        count = 1;
        samples[0].tick = tick;
        samples[0].pos = pos;
    }

    // 새 스냅샷 샘플을 버퍼 끝에 추가합니다. (역전된 과거 틱은 무시하고, 동일 틱은 최신 좌표로 덮어씁니다)
    public bool Push(uint tick, Vector3 pos)
    {
        if (count == 0)
        {
            ResetTo(tick, pos);
            return true;
        }

        int latestIdx = (head + count - 1) % capacity;
        int tickDiff = unchecked((int)(tick - samples[latestIdx].tick));

        // 이미 더 최신 틱을 가지고 있다면 순서가 뒤바뀐 낡은 패킷이므로 무시합니다.
        if (tickDiff < 0) return false;

        // 같은 서버 틱이 다시 왔다면 중복 칸을 늘리지 않고 좌표만 최신 값으로 갱신합니다.
        if (tickDiff == 0)
        {
            samples[latestIdx].pos = pos;
            return true;
        }

        // 여유 칸이 남아 있으면 꼬리에 추가하고, 가득 찼으면 가장 오래된 칸을 덮어씁니다. (O(1), GC 0)
        if (count < capacity)
        {
            int writeIdx = (head + count) % capacity;
            samples[writeIdx].tick = tick;
            samples[writeIdx].pos = pos;
            count++;
        }
        else
        {
            samples[head].tick = tick;
            samples[head].pos = pos;
            head = (head + 1) % capacity;
        }
        return true;
    }

    // 지정한 렌더 틱(renderTick) 시점의 보간 또는 제한 외삽 좌표를 계산합니다. (GC 0)
    public bool Evaluate(double renderTick, float maxExtrapolationTicks, out Vector3 position, out bool isExtrapolating)
    {
        isExtrapolating = false;

        if (count == 0)
        {
            position = Vector3.zero;
            return false;
        }

        if (count == 1)
        {
            position = samples[head].pos;
            return true;
        }

        SnapshotSample oldest = samples[head];
        if (renderTick <= oldest.tick)
        {
            // 아직 렌더 틱이 가장 오래된 샘플 이전이라면 첫 샘플 위치에 머뭅니다.
            position = oldest.pos;
            return true;
        }

        int latestIdx = (head + count - 1) % capacity;
        SnapshotSample latest = samples[latestIdx];
        if (renderTick >= latest.tick)
        {
            // 최신 스냅샷을 넘어선 경우: 직전 두 샘플의 속도로 최대 maxExtrapolationTicks 까지만 제한 외삽합니다.
            double extraTicks = renderTick - latest.tick;
            if (maxExtrapolationTicks <= 0f || extraTicks <= 0.00001)
            {
                position = latest.pos;
                return true;
            }

            int prevIdx = (head + count - 2) % capacity;
            SnapshotSample prev = samples[prevIdx];
            double spanTicks = (double)latest.tick - (double)prev.tick;
            if (spanTicks > 0.0)
            {
                double clampedExtra = extraTicks > maxExtrapolationTicks ? maxExtrapolationTicks : extraTicks;
                Vector3 velocityPerTick = (latest.pos - prev.pos) / (float)spanTicks;
                position = latest.pos + velocityPerTick * (float)clampedExtra;
                isExtrapolating = true;
                return true;
            }

            position = latest.pos;
            return true;
        }

        // oldest.tick < renderTick < latest.tick 구간: 인접한 두 샘플 (s0, s1) 사이를 정밀 선형 보간합니다.
        for (int i = 0; i < count - 1; i++)
        {
            int idx0 = (head + i) % capacity;
            int idx1 = (head + i + 1) % capacity;
            SnapshotSample s0 = samples[idx0];
            SnapshotSample s1 = samples[idx1];

            if (renderTick >= s0.tick && renderTick <= s1.tick)
            {
                double span = (double)s1.tick - (double)s0.tick;
                float t = span > 0.0 ? Mathf.Clamp01((float)((renderTick - s0.tick) / span)) : 1f;
                position = Vector3.Lerp(s0.pos, s1.pos, t);

                // 이미 지난 과거 샘플들은 1칸 여유만 남기고 O(1)로 정리해 탐색 길이를 짧게 유지합니다.
                if (i > 1)
                {
                    int prune = i - 1;
                    head = (head + prune) % capacity;
                    count -= prune;
                }
                return true;
            }
        }

        // 이론상 도달하지 않지만 안전 폴백으로 최신 샘플을 반환합니다.
        position = latest.pos;
        return true;
    }
}
