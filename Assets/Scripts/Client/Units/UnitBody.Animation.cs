using MiniChess.Client.Visuals;
using UnityEngine;

namespace MiniChess.Client.Units
{
    // 동작 애니메이션: 동작 재생, 동작 클립의 이벤트 시간과 길이, 사본 몸체에 지금 애니메이션 상태 옮기기, 애니메이션 멈춤(봉인처럼 굳은 상태).
    public partial class UnitBody
    {
        private bool _animationFrozen;
        private float _speedBeforeFreeze = 1f;
        private static readonly int Skill2RateId = Animator.StringToHash("Skill2Rate");
        private float _skill2Rate = 1f;

        public void SetSkill2Rate(float rate)
        {
            if (_animator == null || _animator.runtimeAnimatorController == null || Mathf.Approximately(rate, _skill2Rate))
                return;
            foreach (var parameter in _animator.parameters)
            {
                if (parameter.nameHash != Skill2RateId || parameter.type != AnimatorControllerParameterType.Float)
                    continue;
                _skill2Rate = Mathf.Clamp(rate, 0.5f, 2f);
                _animator.SetFloat(Skill2RateId, _skill2Rate);
                break;
            }
        }

        public float GetActionRate(UnitAction action) => action == UnitAction.Skill2 ? _skill2Rate : 1f;

        /// <summary>
        /// 애니메이션을 지금 자세 그대로 멈추거나(Animator 속도 0) 멈추기 전 속도로 되돌린다(봉인처럼 굳은 상태).
        /// 멈춘 동안에는 동작을 재생하지 않는다(풀린 뒤 밀린 동작이 재생되지 않게). 애니메이션이 없는 몸체는 무시한다.
        /// </summary>
        public void SetAnimationFrozen(bool frozen)
        {
            if (_animator == null || frozen == _animationFrozen)
                return;

            if (frozen)
                _speedBeforeFreeze = _animator.speed;
            _animator.speed = frozen ? 0f : _speedBeforeFreeze;
            _animationFrozen = frozen;
        }

        /// <summary>source 의 레이어별 지금 상태와 시간, 값 파라미터(트리거 제외)를 이 몸체의 Animator 에 옮긴다.</summary>
        private void CopyAnimation(Animator source)
        {
            if (source == null || _animator == null || source.runtimeAnimatorController == null || _animator.runtimeAnimatorController == null)
                return;

            foreach (AnimatorControllerParameter parameter in source.parameters)
            {
                switch (parameter.type)
                {
                    case AnimatorControllerParameterType.Bool:
                        _animator.SetBool(parameter.nameHash, source.GetBool(parameter.nameHash));
                        break;
                    case AnimatorControllerParameterType.Float:
                        _animator.SetFloat(parameter.nameHash, source.GetFloat(parameter.nameHash));
                        break;
                    case AnimatorControllerParameterType.Int:
                        _animator.SetInteger(parameter.nameHash, source.GetInteger(parameter.nameHash));
                        break;
                }
            }

            for (int layer = 0; layer < source.layerCount && layer < _animator.layerCount; layer++)
            {
                AnimatorStateInfo state = source.GetCurrentAnimatorStateInfo(layer);
                _animator.Play(state.fullPathHash, layer, state.normalizedTime);
            }

            _animator.Update(0f);
        }

        /// <summary>동작 애니메이션을 재생한다(Animator 트리거). 애니메이션이 없는 몸체(캡슐, 리깅 안 된 모델)와 멈춘 몸체는 무시한다.</summary>
        public void PlayAction(UnitAction action)
        {
            if (_animator != null && _animator.runtimeAnimatorController != null && !_animationFrozen)
                _animator.SetTrigger(UnitActions.TriggerId(action));
        }

        /// <summary>
        /// 동작 클립에서 eventName 애니메이션 이벤트(Hit 등)의 첫 시간(초, 동작 시작부터)을 찾는다.
        /// 동작 클립은 지금 컨트롤러(캐릭터별 오버라이드면 바꿔 낀 클립)의 슬롯 클립이다. 애니메이션이 없거나 이벤트가 없으면 null.
        /// </summary>
        public float? GetEventTime(UnitAction action, string eventName)
        {
            AnimationClip clip = FindActionClip(action);
            if (clip == null)
                return null;

            foreach (AnimationEvent animationEvent in clip.events)
            {
                if (animationEvent.functionName == eventName)
                    return animationEvent.time / GetActionRate(action);
            }

            return null;
        }

        /// <summary>캐릭터가 동작 슬롯 클립을 바꿔 끼웠는지(오버라이드). 공용 자리 표시 클립 그대로면 false.</summary>
        public bool HasActionClip(UnitAction action)
        {
            AnimationClip clip = FindActionClip(action);
            return clip != null && clip.name != UnitActions.SlotClipName(action);
        }

        /// <summary>동작 클립 길이(초). 애니메이션이 없으면 0.</summary>
        public float GetActionLength(UnitAction action)
        {
            AnimationClip clip = FindActionClip(action);
            return clip != null ? clip.length / GetActionRate(action) : 0f;
        }

        private AnimationClip FindActionClip(UnitAction action)
        {
            RuntimeAnimatorController controller = _animator != null ? _animator.runtimeAnimatorController : null;
            if (controller == null)
                return null;

            string slot = UnitActions.SlotClipName(action);
            if (controller is AnimatorOverrideController overrides)
                return overrides[slot];

            foreach (AnimationClip clip in controller.animationClips)
            {
                if (clip.name == slot)
                    return clip;
            }

            return null;
        }
    }
}
