using UniRx;
using UnityEngine;

namespace OverMyDeadBody
{
    public sealed class PracticeRoomManager : MonoBehaviour
    {
        [SerializeField] private PlatformerMotor player;
        [SerializeField] private PlatformerInput input;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private GameObject completionBanner;
        [SerializeField] private float fallLimit = -6.2f;

        private readonly CompositeDisposable subscriptions = new();

        private void OnEnable() => input.RestartPressed.Subscribe(_ => Restart()).AddTo(subscriptions);

        private void OnDisable() => subscriptions.Clear();

        private void FixedUpdate()
        {
            if (player.Position.y < fallLimit)
                Restart();
        }

        public void Restart()
        {
            completionBanner.SetActive(false);
            player.Respawn(spawnPoint.position);
        }

        public void Complete() => completionBanner.SetActive(true);
    }
}
