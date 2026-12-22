using MiniChess.Core.Combat;
using UnityEngine;

namespace MiniChess.Client.Presentation
{
    // 2D 전투음. 같은 프레임의 광역 타격과 동시 처치는 한 번씩만 들린다.
    internal sealed class BattleAudio
    {
        private readonly AudioSource _player;
        private readonly AudioClip _draw = Resources.Load<AudioClip>("BattleAudio/Draw");
        private readonly AudioClip _cast = Resources.Load<AudioClip>("BattleAudio/Cast");
        private readonly AudioClip _strike = Resources.Load<AudioClip>("BattleAudio/Strike");
        private readonly AudioClip _guard = Resources.Load<AudioClip>("BattleAudio/Guard");
        private readonly AudioClip _defeat = Resources.Load<AudioClip>("BattleAudio/Defeat");
        private int _lastHit = -1;
        private int _lastDefeat = -1;

        public BattleAudio(GameObject parent)
        {
            _player = parent.AddComponent<AudioSource>();
            _player.spatialBlend = 0f;
            _player.playOnAwake = false;
        }

        public void Stop() => _player.Stop();

        public void Prepare(bool skill)
        {
            Play(skill ? _cast : _draw, skill ? 0.40f : 0.32f);
        }

        public void Hit(DamageType type, bool absorbed)
        {
            if (_lastHit == Time.frameCount || type == DamageType.DoT ||
                type == DamageType.MarkBonus || type == DamageType.Fatigue)
                return;
            _lastHit = Time.frameCount;
            Play(absorbed ? _guard : _strike, 0.62f);
        }

        public void Defeat()
        {
            if (_lastDefeat == Time.frameCount)
                return;
            _lastDefeat = Time.frameCount;
            Play(_defeat, 0.45f);
        }

        private void Play(AudioClip clip, float volume)
        {
            if (clip != null && _player.isActiveAndEnabled)
                _player.PlayOneShot(clip, volume);
        }
    }
}
