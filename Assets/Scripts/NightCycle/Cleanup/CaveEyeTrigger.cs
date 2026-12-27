using Core;
using UnityEngine;
using Zenject;

namespace NightCycle
{
    [DefaultExecutionOrder(100)]
    public sealed class CaveEyeTrigger : MonoBehaviour
    {
        [SerializeField] private EyeApparition _eye;
        [Inject] private WorldState _world;
        [Inject] private FirstPersonController _player;

        private void Start()
        {
            var state = _world.caveEye;
            if (state.triggered && (state.remaining > 0f || state.dissolve < 1f))
                _eye.RunTimed(_world);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_world.caveEye.triggered || other.transform.root != _player.transform.root) return;
            _world.caveEye = new WorldState.CaveEyeState
            {
                triggered = true, remaining = 5f, dissolve = 1f
            };
            _eye.RunTimed(_world);
        }

        private void Update()
        {
            ref var state = ref _world.caveEye;
            if (!state.placed || state.remaining <= 0f) return;
            state.remaining = Mathf.Max(0f, state.remaining - Time.deltaTime);
            if (state.remaining == 0f) _eye.Evaporate();
        }
    }
}
