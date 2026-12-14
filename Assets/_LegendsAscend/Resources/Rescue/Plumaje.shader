Shader "LegendsAscend/Rescue/Plumaje"
{
    Properties
    {
        [MainTexture] _BaseMap("Plumaje", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Output { float4 clip:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1; float2 uv:TEXCOORD2; float3 local:TEXCOORD3; };
            Output vert(Input v)
            {
                Output o;
                o.local=v.vertex.xyz;
                o.world=TransformObjectToWorld(v.vertex.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);o.uv=v.uv;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half3 n=normalize(i.normal);
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half rim=pow(saturate(1-abs(dot(n,view))),3);
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half light=.73+.38*abs(dot(n,normalize(half3(.32,.77,.42))));
                half tip=smoothstep(.27,.49,abs(i.local.x));
                half3 shade=lerp(half3(.94,.975,1.12),half3(.83,.88,1.04),tip);
                half3 color=albedo*light*shade;
                color+=rim*half3(.18,.21,.27)*.72;
                return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
