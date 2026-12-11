// 평면 자르기(포탈 통과용) 공용 코드. 캐릭터와 같이 관문을 지나는 것(몸, 무기, 실, 무기 궤적 등)을 그리는 셰이더가 함께 쓴다.
//   평면 너머를 지우고, 평면에 닿는 자리(남는 쪽으로 _ClipGlowWidth 안)를 _ClipGlowColor 로 빛나게 한다. 닿는 자리를 따라 빛나는 띠가 곧 차원문 표면에 닿은 윤곽이다.
//   쓰는 셰이더가 할 일:
//   - Properties 에 _ClipPlane (Vector), _ClipGlowColor (HDR Color), _ClipGlowWidth (Float) 를 두고,
//     UnityPerMaterial CBUFFER 에 float4 _ClipPlane; half4 _ClipGlowColor; float _ClipGlowWidth; 를 넣는다(SRP Batcher 호환이라 셰이더마다 직접 넣는다).
//   - 자를 패스에 #pragma multi_compile_local _ _PLANE_CLIP 을 두고, CBUFFER 뒤에서 이 파일을 include 한다.
//   - 색을 그리는 패스는 PlaneClipGlow(월드 위치)로 자르고 발광 세기(0~1)를 받아 색에 섞는다. 깊이/그림자 패스는 PlaneClip(월드 위치)로 자르기만 한다.
//   - 키워드가 꺼진 평소 변형에서는 둘 다 아무것도 하지 않는다(clip 이 없어 다른 유닛에 비용이 없다).
//   _ClipPlane: xyz = 법선(이 쪽을 지운다), w = -dot(법선, 평면 위 한 점).
//   통과하는 유닛만 머티리얼을 복제해 키워드를 켜고 값을 넣는다(PortalClip).
#ifndef MINICHESS_PLANE_CLIP_INCLUDED
#define MINICHESS_PLANE_CLIP_INCLUDED

#if _PLANE_CLIP
    // 남는 쪽으로 평면까지 거리. 음수면 지울 쪽이다.
    float PlaneClipDistance(float3 positionWS)
    {
        return -(dot(_ClipPlane.xyz, positionWS) + _ClipPlane.w);
    }

    // 평면 너머면 버린다.
    void PlaneClip(float3 positionWS)
    {
        clip(PlaneClipDistance(positionWS));
    }

    // 평면 너머면 버리고, 평면에 닿는 자리의 발광 세기(평면에서 1, _ClipGlowWidth 떨어지면 0)를 돌려준다.
    half PlaneClipGlow(float3 positionWS)
    {
        float distance = PlaneClipDistance(positionWS);
        clip(distance);
        half glow = saturate(1.0 - distance / max(_ClipGlowWidth, 1e-4));
        return glow * glow;
    }
#else
    void PlaneClip(float3 positionWS) { }
    half PlaneClipGlow(float3 positionWS) { return 0; }
#endif

#endif
