// ===== 게임 모드 3종 메타데이터 카탈로그 (30단계) =====
using System;
using GameProtocol;
using UnityEngine;

// 서버(Server_Game/server/main.go 의 getGameModeSpec)와 100% 동기화된 게임 모드 3종 정의입니다.
public sealed class GameModeDef
{
    public readonly GameMode Mode;
    public readonly string QueryKey;
    public readonly string DisplayName;
    public readonly string BannerTitle;
    public readonly string ShortSubtitle;
    public readonly string PlayersBadge;
    public readonly string RuleSummary;
    public readonly string RewardBadge;
    public readonly string WaitingHint;
    public readonly int MaxPlayers;
    public readonly float DurationSeconds;
    public readonly Color AccentColor;

    public GameModeDef(
        GameMode mode,
        string queryKey,
        string displayName,
        string bannerTitle,
        string shortSubtitle,
        string playersBadge,
        string ruleSummary,
        string rewardBadge,
        string waitingHint,
        int maxPlayers,
        float durationSeconds,
        Color accentColor)
    {
        Mode = mode;
        QueryKey = queryKey;
        DisplayName = displayName;
        BannerTitle = bannerTitle;
        ShortSubtitle = shortSubtitle;
        PlayersBadge = playersBadge;
        RuleSummary = ruleSummary;
        RewardBadge = rewardBadge;
        WaitingHint = waitingHint;
        MaxPlayers = maxPlayers;
        DurationSeconds = durationSeconds;
        AccentColor = accentColor;
    }
}

public static class GameModeCatalog
{
    public static readonly GameModeDef[] AllModes =
    {
        new GameModeDef(
            GameMode.BattleRoyale,
            "battle_royale",
            "배틀로얄",
            "솔로 배틀로얄",
            "6인 경쟁전 · 3분 30초 · 아레나 워든",
            "최대 6인 경쟁",
            "실유저 우선 매칭(15초 초과 시 AI 봇 충원)\n1회 부활 · 60초 후 중앙 보스 등장",
            "코인 100% · 트로피 100%",
            "다른 플레이어 탐색 중... (15초 초과 시 AI 봇 충원)",
            6,
            210f,
            new Color(0.32f, 0.86f, 1.00f, 1f)
        ),
        new GameModeDef(
            GameMode.BotPractice,
            "bot_practice",
            "봇 연습전",
            "AI 봇 연습전",
            "솔로 1인 + AI 5봇 · 대기 없이 즉시 출격",
            "솔로 1인 + 5봇",
            "대기 시간 0초 즉시 매칭 성사\n스킬 카드·보스전 연습용 (트로피 안전)",
            "코인 30% · 트로피 변동 없음",
            "AI 봇 5기 준비 중... 곧 즉시 출격합니다!",
            6,
            210f,
            new Color(0.34f, 0.92f, 0.68f, 1f)
        ),
        new GameModeDef(
            GameMode.SpeedDuel,
            "speed_duel",
            "스피드 듀얼",
            "스피드 듀얼 1v1",
            "1v1 축소 자기장 · 1분 30초 초고속 결투",
            "1v1 (최대 2인)",
            "축소 자기장(±26m×±13m) 근접 개전\n부활 없음 단판 승부 (8초 초과 시 AI 봇)",
            "코인 60% · 트로피 50%",
            "결투 상대 탐색 중... (8초 초과 시 AI 봇 매칭)",
            2,
            90f,
            new Color(1.00f, 0.68f, 0.28f, 1f)
        )
    };

    public static GameModeDef Find(GameMode mode)
    {
        for (int i = 0; i < AllModes.Length; i++)
        {
            if (AllModes[i].Mode == mode) return AllModes[i];
        }
        return AllModes[0];
    }

    public static GameModeDef FindByQueryKey(string queryKey)
    {
        if (!string.IsNullOrEmpty(queryKey))
        {
            for (int i = 0; i < AllModes.Length; i++)
            {
                if (string.Equals(AllModes[i].QueryKey, queryKey, StringComparison.OrdinalIgnoreCase))
                {
                    return AllModes[i];
                }
            }
        }
        return AllModes[0];
    }

    // 음수 플레이어 ID 는 서버 권위 AI 봇이므로 "BOT #N" 으로 깔끔하게 표시합니다.
    public static string FormatPlayerLabel(long playerId)
    {
        if (playerId < 0) return "BOT #" + (-playerId);
        return "플레이어 " + playerId;
    }
}
