Shader "ArenaRogue/URP/SafeZoneWall"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1.0, 0.14, 0.24, 0.34)
        _EdgeColor ("Edge Glow Color", Color) = (1.0, 0.42, 0.25, 0.95)
        _GridScale ("World Grid Scale", Float) = 0.65
        _GridLineWidth ("Grid Line Width", Range(0.02, 0.3)) = 0.085
        _ScanSpeed ("Scanline Speed", Float) = 1.6
        _ScanDensity ("Scanline Density", Float) = 0.55
        _PulseSpeed ("Pulse Speed", Float) = 3.0
        _BottomGlowHeight ("Bottom Glow Ratio", Range(0.02, 0.45)) = 0.18
        _TopFadeStart ("Top Fade Start", Range(0.2, 0.95)) = 0.45
        _Intensity ("Emission Intensity", Float) = 1.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SafeZoneWallForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // SRP Batcher 100% 호환을 위해 모든 머티리얼 프로퍼티를 UnityPerMaterial CBUFFER 에 묶습니다.
            // 모바일 URP(Depth/Opaque Texture 미사용) 환경에서도 텍스처 샘플링 없이 가볍게 동작합니다.
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                float _GridScale;
                float _GridLineWidth;
                float _ScanSpeed;
                float _ScanDensity;
                float _PulseSpeed;
                float _BottomGlowHeight;
                float _TopFadeStart;
                float _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float2 uv          : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionHCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 사각 벽면(동·서·남·북) 어느 축이든 X+Z 합은 벽을 따라 1m 간격으로 일정하게 증가하므로
                // SafeBoundX/Z 축소로 벽 길이가 줄어들어도 에너지 패턴이 찌그러지지 않습니다.
                float uWorld = input.positionWS.x + input.positionWS.z;
                float vWorld = input.positionWS.y;

                // 1) 월드 좌표 기반 대각 다이아몬드 에너지 격자
                float2 diagCoord = float2(uWorld + vWorld, uWorld - vWorld) * _GridScale;
                float2 cellDist = abs(frac(diagCoord) - 0.5);
                float edgeDist = min(cellDist.x, cellDist.y);
                float gridLine = 1.0 - smoothstep(_GridLineWidth * 0.45, _GridLineWidth, edgeDist);

                // 2) 아래에서 위로 흐르는 수직 에너지 스캔라인
                float scanPhase = (vWorld * _ScanDensity - _Time.y * _ScanSpeed) * 6.2831853;
                float scanRaw = saturate(sin(scanPhase) * 0.5 + 0.5);
                float scanBand = scanRaw * scanRaw * scanRaw;

                // 3) 시간 기반 미세 맥동 (Phase 가 올라갈수록 _PulseSpeed 로 빨라집니다)
                float pulse = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed + uWorld * 0.22);

                // 4) 바닥 접지 발광 (uv.y = 0) 및 상단 소프트 페이드 아웃 (uv.y -> 1)
                float vNorm = saturate(input.uv.y);
                float bottomGlow = 1.0 - smoothstep(0.0, _BottomGlowHeight, vNorm);
                bottomGlow *= bottomGlow;
                float topFade = 1.0 - smoothstep(_TopFadeStart, 1.0, vNorm);

                // 5) 최종 색상 및 알파 합성
                half energyMask = saturate((half)(gridLine * 0.58 + scanBand * 0.34 + bottomGlow * 1.15));
                half3 finalRgb = lerp(_BaseColor.rgb, _EdgeColor.rgb, energyMask) * (half)(_Intensity * pulse);
                half finalAlpha = saturate(
                    (_BaseColor.a + (half)(gridLine * 0.24 + scanBand * 0.14 + bottomGlow * 0.60))
                    * (half)topFade
                    * (half)pulse
                );

                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
