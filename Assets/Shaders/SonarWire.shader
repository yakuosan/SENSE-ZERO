// スイカ割り（視覚を奪う検査）のソナー表示用シェーダー（URP・WebGL 対応）。
// ふだんは真っ黒で、ソナーの波（_SonarOrigin から広がる半径 _SonarRadius の輪）が通った所だけ、
// メッシュの辺がワイヤーフレームで浮かび上がる。
// WebGL はジオメトリシェーダーが使えないので、辺は「三角形ごとの重心座標」を UV3 に持たせて描く。
// 重心座標は SonarWireMesh が実行時に作る（四角形の対角線の辺は成分に 1 を足して描かないようにしてある）。
Shader "SenseZero/SonarWire"
{
    Properties
    {
        _WireColor ("Wire Color", Color) = (0.75, 0.80, 0.78, 1)
        _BaseColor ("Base Color", Color) = (0, 0, 0, 1)
        _LineWidth ("Line Width (px)", Float) = 1.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "SonarWire"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WireColor;
                half4 _BaseColor;
                float _LineWidth;
            CBUFFER_END

            // SonarRevealController が毎フレーム設定するグローバル値
            float4 _SonarOrigin;
            float  _SonarRadius;
            float  _SonarActive;     // 0..1（波が消えていくときに下がる）
            float  _SonarBand;       // 波の輪の太さ（m）
            float  _SonarTrail;      // 輪の内側に残る光の長さ（m）
            float  _SonarFlash;      // 0..1：段階の始めに、部屋全体を一瞬だけ見せる（2026-10-27）

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 bary       : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 bary       : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.bary = v.bary;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 辺の線：重心座標のいちばん小さい成分が 0 に近い所。fwidth で画面上の太さを一定にする
                float3 d = fwidth(i.bary);
                float3 a = smoothstep(float3(0, 0, 0), d * _LineWidth, i.bary);
                float edge = 1.0 - min(min(a.x, a.y), a.z);   // line は HLSL の予約語なので使えない

                // ソナー：輪の近くが最も明るく、輪の内側に少しだけ光が残る
                float dist = distance(i.positionWS, _SonarOrigin.xyz);
                float ring = exp(-pow((dist - _SonarRadius) / max(_SonarBand, 1e-3), 2.0));
                float trail = (dist < _SonarRadius) ? saturate(1.0 - (_SonarRadius - dist) / max(_SonarTrail, 1e-3)) * 0.6 : 0.0;
                float reveal = max(saturate(ring + trail) * _SonarActive, _SonarFlash);

                // 一瞬の光の間は、面もうっすら見せて形を読みやすくする
                half3 col = _BaseColor.rgb + _WireColor.rgb * (edge * reveal + 0.12 * _SonarFlash);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // 深度だけを書くパス（URP の深度プリパスやシャドウを使う場合のため）
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
