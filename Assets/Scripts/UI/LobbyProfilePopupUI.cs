// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using GameProtocol;       // GetLobbyProfileRes, MatchHistoryEntry, LeaderboardEntry 패킷 양식입니다.
using System.Text;        // StringBuilder 로 팝업 갱신 시 문자열 GC 를 최소화합니다.
using TMPro;              // TextMeshProUGUI 도구입니다.
using UnityEngine;        // 유니티의 기본 도구입니다.
using UnityEngine.UI;     // Button, Image 도구입니다.

// [27단계] 로비 상단 좌측 프로필 배지를 눌렀을 때 열리는 2탭 팝업([최근 10경기 전적] / [트로피 TOP 10 리더보드])입니다.
// 고정 10행 슬롯을 재사용해 팝업을 여러 번 열어도 불필요한 Instantiate/Destroy 가 발생하지 않습니다.
public class LobbyProfilePopupUI : MonoBehaviour
{
    // ===== 팝업 창 / 헤더 / 탭 연결 =====
    [Header("팝업 기본 요소")]
    [SerializeField] private Button dimBackgroundButton;            // 바깥 어두운 영역 클릭 시 닫기 버튼입니다.
    [SerializeField] private Button closeButton;                    // 우상단 [X] 닫기 버튼입니다.
    [SerializeField] private Button refreshButton;                  // 우상단 [새로고침] 버튼입니다.
    [SerializeField] private TextMeshProUGUI headerPlayerNameText;  // 상단 닉네임 및 플레이어 ID 표시입니다.
    [SerializeField] private TextMeshProUGUI headerStatsText;       // 상단 보유 트로피·코인·보석 요약 표시입니다.
    [SerializeField] private TextMeshProUGUI statusMessageText;     // 로딩/오류/빈 데이터 안내 문구입니다.
    [SerializeField] private TextMeshProUGUI myGlobalRankText;      // 하단 내 전체 트로피 순위 요약 문구입니다.

    [Header("탭 전환 버튼 및 패널")]
    [SerializeField] private Button historyTabButton;               // [최근 10경기 전적] 탭 버튼입니다.
    [SerializeField] private Button leaderboardTabButton;           // [리더보드 TOP 10] 탭 버튼입니다.
    [SerializeField] private Image historyTabBg;                    // 전적 탭 활성화 색상 표시용 이미지입니다.
    [SerializeField] private Image leaderboardTabBg;                // 리더보드 탭 활성화 색상 표시용 이미지입니다.
    [SerializeField] private GameObject historyPanel;               // 전적 10행 컨테이너입니다.
    [SerializeField] private GameObject leaderboardPanel;           // 리더보드 10행 컨테이너입니다.

    [Header("재사용 고정 10행 슬롯")]
    [SerializeField] private TextMeshProUGUI[] historyRows;         // 최근 10경기 텍스트 슬롯입니다.
    [SerializeField] private Image[] historyRowBgs;                 // 최근 10경기 행 배경 이미지입니다.
    [SerializeField] private TextMeshProUGUI[] leaderboardRows;     // 트로피 TOP 10 텍스트 슬롯입니다.
    [SerializeField] private Image[] leaderboardRowBgs;             // 트로피 TOP 10 행 배경 이미지입니다.

    [Header("강조 색상")]
    [SerializeField] private Color activeTabColor = new Color(0.24f, 0.78f, 1f, 1f);
    [SerializeField] private Color inactiveTabColor = new Color(0.18f, 0.25f, 0.42f, 0.90f);
    [SerializeField] private Color rowEvenColor = new Color(0.08f, 0.14f, 0.26f, 0.86f);
    [SerializeField] private Color rowOddColor = new Color(0.11f, 0.18f, 0.32f, 0.86f);
    [SerializeField] private Color rowGoldColor = new Color(0.36f, 0.28f, 0.08f, 0.92f);
    [SerializeField] private Color rowSilverColor = new Color(0.20f, 0.28f, 0.38f, 0.92f);
    [SerializeField] private Color rowBronzeColor = new Color(0.30f, 0.18f, 0.12f, 0.92f);
    [SerializeField] private Color rowMyHighlightColor = new Color(0.10f, 0.34f, 0.46f, 0.95f);

    // ===== 내부 상태 변수 =====
    private bool showingLeaderboard = false;
    private bool isFetching = false;
    private GetLobbyProfileRes cachedResponse;
    private readonly StringBuilder sb = new StringBuilder(160);

    public bool IsOpen { get { return gameObject.activeSelf; } }

    private void Awake()
    {
        if (dimBackgroundButton != null) dimBackgroundButton.onClick.AddListener(Close);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (refreshButton != null) refreshButton.onClick.AddListener(RequestRefresh);
        if (historyTabButton != null) historyTabButton.onClick.AddListener(ShowHistoryTab);
        if (leaderboardTabButton != null) leaderboardTabButton.onClick.AddListener(ShowLeaderboardTab);
        ApplyTabVisuals();
    }

    // 팝업을 열고 서버에서 최신 전적 및 리더보드 TOP 10 을 조회합니다.
    public void Open(bool openLeaderboardTab = false)
    {
        showingLeaderboard = openLeaderboardTab;
        gameObject.SetActive(true);
        ApplyTabVisuals();
        UpdateHeaderFromLocalCache();
        RequestRefresh();
    }

    // 팝업을 닫습니다.
    public void Close()
    {
        gameObject.SetActive(false);
    }

    public void ShowHistoryTab()
    {
        showingLeaderboard = false;
        ApplyTabVisuals();
        RenderCurrentTab();
    }

    public void ShowLeaderboardTab()
    {
        showingLeaderboard = true;
        ApplyTabVisuals();
        RenderCurrentTab();
    }

    // 서버에 /lobby/profile 요청을 보내 최신 전적과 리더보드를 새로고침합니다.
    public void RequestRefresh()
    {
        if (isFetching) return;

        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || !nm.IsLoggedIn)
        {
            SetStatus("서버 로그인 후 전적과 리더보드를 확인할 수 있습니다.");
            ClearRows(historyRows, historyRowBgs);
            ClearRows(leaderboardRows, leaderboardRowBgs);
            return;
        }

        isFetching = true;
        if (refreshButton != null) refreshButton.interactable = false;
        SetStatus("서버에서 최신 전적 및 트로피 TOP 10 을 불러오는 중...");

        nm.FetchLobbyProfile(OnLobbyProfileLoaded);
    }

    private void OnLobbyProfileLoaded(GetLobbyProfileRes res, string errorMsg)
    {
        isFetching = false;
        if (refreshButton != null) refreshButton.interactable = true;
        if (!gameObject.activeInHierarchy) return;

        if (res == null || !res.Success)
        {
            string msg = !string.IsNullOrEmpty(errorMsg) ? errorMsg : "전적·리더보드 조회에 실패했습니다.";
            SetStatus(msg);
            AudioManager.Sfx(SfxType.UiError);
            return;
        }

        cachedResponse = res;
        UpdateHeaderFromLocalCache();
        UpdateMyGlobalRankBar(res.MyGlobalRank);
        RenderCurrentTab();
    }

    private void ApplyTabVisuals()
    {
        if (historyPanel != null) historyPanel.SetActive(!showingLeaderboard);
        if (leaderboardPanel != null) leaderboardPanel.SetActive(showingLeaderboard);
        if (historyTabBg != null) historyTabBg.color = !showingLeaderboard ? activeTabColor : inactiveTabColor;
        if (leaderboardTabBg != null) leaderboardTabBg.color = showingLeaderboard ? activeTabColor : inactiveTabColor;
    }

    private void UpdateHeaderFromLocalCache()
    {
        NetworkManager nm = NetworkManager.Instance;
        if (nm == null) return;

        if (headerPlayerNameText != null)
        {
            string nick = string.IsNullOrEmpty(nm.Nickname) ? "STAR #" + nm.MyPlayerId : nm.Nickname;
            sb.Clear();
            sb.Append(nick).Append("  <color=#8FB8E8><size=75%>(ID ").Append(nm.MyPlayerId).Append(")</size></color>");
            headerPlayerNameText.text = sb.ToString();
        }

        if (headerStatsText != null && nm.PlayerProfile != null)
        {
            PlayerProfileData p = nm.PlayerProfile;
            sb.Clear();
            sb.Append("<color=#FFD54F>트로피 ").Append(p.Trophies.ToString("N0"))
              .Append("</color>   <color=#FFE082>코인 ").Append(p.Coins.ToString("N0"))
              .Append("</color>   <color=#64FFDA>보석 ").Append(p.Gems.ToString("N0")).Append("</color>");
            headerStatsText.text = sb.ToString();
        }
    }

    private void UpdateMyGlobalRankBar(int globalRank)
    {
        if (myGlobalRankText == null) return;
        NetworkManager nm = NetworkManager.Instance;
        long trophies = (nm != null && nm.PlayerProfile != null) ? nm.PlayerProfile.Trophies : 0;

        sb.Clear();
        if (globalRank > 0)
        {
            sb.Append("내 전체 랭킹: <color=#64E8FF>#").Append(globalRank)
              .Append("</color>   |   보유 트로피: <color=#FFD54F>").Append(trophies.ToString("N0")).Append("</color>");
        }
        else
        {
            sb.Append("내 전체 랭킹: <color=#9CB4D4>집계 대기 중</color>   |   보유 트로피: <color=#FFD54F>")
              .Append(trophies.ToString("N0")).Append("</color>");
        }
        myGlobalRankText.text = sb.ToString();
    }

    private void RenderCurrentTab()
    {
        if (cachedResponse == null) return;

        if (!showingLeaderboard)
        {
            RenderHistoryRows();
        }
        else
        {
            RenderLeaderboardRows();
        }
    }

    private void RenderHistoryRows()
    {
        if (historyRows == null) return;
        int count = cachedResponse.RecentMatches != null ? cachedResponse.RecentMatches.Count : 0;

        if (count == 0)
        {
            SetStatus("아직 완료된 경기 기록이 없습니다. 첫 배틀로얄을 플레이해 보세요!");
            ClearRows(historyRows, historyRowBgs);
            return;
        }

        SetStatus("");
        for (int i = 0; i < historyRows.Length; i++)
        {
            TextMeshProUGUI rowText = historyRows[i];
            Image rowBg = (historyRowBgs != null && i < historyRowBgs.Length) ? historyRowBgs[i] : null;

            if (i >= count)
            {
                if (rowBg != null) rowBg.gameObject.SetActive(false);
                else if (rowText != null) rowText.gameObject.SetActive(false);
                continue;
            }

            MatchHistoryEntry e = cachedResponse.RecentMatches[i];
            if (rowBg != null)
            {
                rowBg.gameObject.SetActive(true);
                if (e.Rank == 1) rowBg.color = rowGoldColor;
                else if (e.Rank == 2) rowBg.color = rowSilverColor;
                else if (e.Rank == 3) rowBg.color = rowBronzeColor;
                else rowBg.color = (i % 2 == 0) ? rowEvenColor : rowOddColor;
            }
            if (rowText != null)
            {
                rowText.gameObject.SetActive(true);
                int totalSec = Mathf.Max(0, Mathf.FloorToInt(e.SurviveSeconds));
                int mm = totalSec / 60;
                int ss = totalSec % 60;

                sb.Clear();
                if (e.Rank == 1) sb.Append("<color=#FFD54F><b>1위 우승</b></color>");
                else if (e.Rank <= 3) sb.Append("<color=#64E8FF><b>").Append(e.Rank).Append("위</b></color>");
                else sb.Append("<color=#D0DCEB><b>").Append(e.Rank).Append("위</b></color>");

                sb.Append("    처치 <color=#FFFFFF>").Append(e.Kills).Append("</color>")
                  .Append("    생존 <color=#B8D4F2>").Append(mm.ToString("00")).Append(':').Append(ss.ToString("00")).Append("</color>")
                  .Append("    <color=#FFE082>+").Append(e.CoinsDelta).Append(" 코인</color>")
                  .Append("    ");

                if (e.TrophiesDelta > 0)
                {
                    sb.Append("<color=#69F0AE>+").Append(e.TrophiesDelta).Append(" 트로피</color>");
                }
                else if (e.TrophiesDelta < 0)
                {
                    sb.Append("<color=#FF6E6E>").Append(e.TrophiesDelta).Append(" 트로피</color>");
                }
                else
                {
                    sb.Append("<color=#B0BEC5>±0 트로피</color>");
                }

                rowText.text = sb.ToString();
            }
        }
    }

    private void RenderLeaderboardRows()
    {
        if (leaderboardRows == null) return;
        int count = cachedResponse.Leaderboard != null ? cachedResponse.Leaderboard.Count : 0;

        if (count == 0)
        {
            SetStatus("아직 리더보드에 등록된 플레이어가 없습니다.");
            ClearRows(leaderboardRows, leaderboardRowBgs);
            return;
        }

        SetStatus("");
        long myId = NetworkManager.Instance != null ? NetworkManager.Instance.MyPlayerId : 0;

        for (int i = 0; i < leaderboardRows.Length; i++)
        {
            TextMeshProUGUI rowText = leaderboardRows[i];
            Image rowBg = (leaderboardRowBgs != null && i < leaderboardRowBgs.Length) ? leaderboardRowBgs[i] : null;

            if (i >= count)
            {
                if (rowBg != null) rowBg.gameObject.SetActive(false);
                else if (rowText != null) rowText.gameObject.SetActive(false);
                continue;
            }

            LeaderboardEntry e = cachedResponse.Leaderboard[i];
            bool isMe = myId > 0 && e.PlayerId == myId;

            if (rowBg != null)
            {
                rowBg.gameObject.SetActive(true);
                if (isMe) rowBg.color = rowMyHighlightColor;
                else if (e.Rank == 1) rowBg.color = rowGoldColor;
                else if (e.Rank == 2) rowBg.color = rowSilverColor;
                else if (e.Rank == 3) rowBg.color = rowBronzeColor;
                else rowBg.color = (i % 2 == 0) ? rowEvenColor : rowOddColor;
            }
            if (rowText != null)
            {
                rowText.gameObject.SetActive(true);
                sb.Clear();
                if (e.Rank == 1) sb.Append("<color=#FFD54F><b>#1</b></color>");
                else if (e.Rank == 2) sb.Append("<color=#E0F2FF><b>#2</b></color>");
                else if (e.Rank == 3) sb.Append("<color=#FFB74D><b>#3</b></color>");
                else sb.Append("<color=#A6C0DC><b>#").Append(e.Rank).Append("</b></color>");

                sb.Append("    ");
                if (isMe) sb.Append("<color=#64FFDA><b>").Append(e.Nickname).Append(" (나)</b></color>");
                else sb.Append("<color=#F2F7FF>").Append(e.Nickname).Append("</color>");

                sb.Append("      <color=#FFD54F><b>").Append(e.Trophies.ToString("N0")).Append(" 트로피</b></color>");
                rowText.text = sb.ToString();
            }
        }
    }

    private static void ClearRows(TextMeshProUGUI[] rows, Image[] bgs)
    {
        if (bgs != null)
        {
            for (int i = 0; i < bgs.Length; i++)
            {
                if (bgs[i] != null) bgs[i].gameObject.SetActive(false);
            }
        }
        if (rows != null)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] != null) rows[i].gameObject.SetActive(false);
            }
        }
    }

    private void SetStatus(string msg)
    {
        if (statusMessageText == null) return;
        statusMessageText.text = msg;
        statusMessageText.gameObject.SetActive(!string.IsNullOrEmpty(msg));
    }
}
