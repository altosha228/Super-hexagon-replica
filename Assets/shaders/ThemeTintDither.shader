Shader "UI/ThemeTintDither"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Theme Tint (float)", Color) = (1,1,1,1)
        _Dither ("Dither strength (LSB)", Range(0,2)) = 1

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                float4 color         : COLOR;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _Color;            // цвет-акцент темы в float (не квантуется до 8 бит)
            float4 _TextureSampleAdd;
            float4 _ClipRect;
            float _Dither;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);

                // texcoord.x = 1: вершинный цвет это множитель яркости, умножаем на float-акцент
                // texcoord.x = 0: вершинный цвет используется как есть
                float useTint = v.texcoord.x;
                float3 rgb = lerp(v.color.rgb, v.color.rgb * _Color.rgb, useTint);
                OUT.color = float4(rgb, v.color.a * _Color.a);
                return OUT;
            }

            float4 frag(v2f IN) : SV_Target
            {
                float4 color = (tex2D(_MainTex, float2(0.5, 0.5)) + _TextureSampleAdd) * IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                // пространственный дизеринг: треугольный шум +-1/255 в пространстве вывода,
                // размывает 8-битные ступеньки
                #ifdef UNITY_COLORSPACE_GAMMA
                    float3 enc = color.rgb;
                #else
                    float3 enc = LinearToGammaSpace(max(color.rgb, 0.0));
                #endif

                float2 p = IN.vertex.xy;
                float n1 = frac(52.9829189 * frac(dot(p,              float2(0.06711056, 0.00583715))));
                float n2 = frac(52.9829189 * frac(dot(p + float2(17.0, 31.0), float2(0.06711056, 0.00583715))));
                enc += ((n1 + n2) - 1.0) * _Dither / 255.0;

                #ifdef UNITY_COLORSPACE_GAMMA
                    color.rgb = enc;
                #else
                    color.rgb = GammaToLinearSpace(max(enc, 0.0));
                #endif

                return color;
            }
        ENDCG
        }
    }
}