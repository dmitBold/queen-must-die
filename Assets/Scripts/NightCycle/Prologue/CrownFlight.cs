using System.Collections;
using UI;
using UnityEngine;
using UnityEngine.Events;
using Zenject;

namespace NightCycle
{
    /// <summary>
    /// Полёты короны Александра. По взаимодействию корона снимается с головы, подлетает и левитирует перед камерой игрока
    /// глазом к ней, затем уходит за верх кадра, «ложась» на голову Бет, и пропадает; дальше вызывается _onLanded.
    /// В катсцене смерти Александра корона возвращается с головы Бет на его голову и снова улетает к Бет, уже без левитации.
    /// Висит на самой короне (меш на кости головы). Глаз меша смотрит по локальной −Y, верх короны — локальная +Z.
    /// </summary>
    public class CrownFlight : MonoBehaviour
    {
        /// <summary>Объект взаимодействия с короной. Выключается в начале полёта, чтобы корону нельзя было взять дважды.</summary>
        [SerializeField] private GameObject _interaction;
        /// <summary>Камера катсцены, глазами Бет. От неё считаются полёты внутри катсцены.</summary>
        [SerializeField] private Transform _cutsceneView;
        /// <summary>Вызывается, когда корона после взаимодействия «легла» на голову Бет. Управление при этом не возвращается: его вернёт катсцена.</summary>
        [SerializeField] private UnityEvent _onLanded;

        /// <summary>Высота взлёта над головой Александра, м.</summary>
        [SerializeField] private float _riseHeight = 0.4f;
        /// <summary>Длительность взлёта, с.</summary>
        [SerializeField] private float _riseDuration = 0.8f;
        /// <summary>Длительность подлёта к игроку, с.</summary>
        [SerializeField] private float _approachDuration = 1.5f;
        /// <summary>Расстояние от камеры до центра короны во время левитации, м. Корона должна целиком влезать в кадр.</summary>
        [SerializeField] private float _hoverDistance = 0.7f;
        /// <summary>Длительность левитации перед камерой, с.</summary>
        [SerializeField] private float _hoverDuration = 1.5f;
        /// <summary>Амплитуда покачивания при левитации, м.</summary>
        [SerializeField] private float _bobAmplitude = 0.015f;
        /// <summary>Частота покачивания при левитации, колебаний в секунду.</summary>
        [SerializeField] private float _bobFrequency = 0.8f;
        /// <summary>Длительность полёта на голову, с.</summary>
        [SerializeField] private float _crownDuration = 1f;
        /// <summary>Высота центра короны над камерой, когда она «лежит» на голове Бет, м.</summary>
        [SerializeField] private float _headHeight = 0.35f;
        /// <summary>Насколько выше головы корона поднимается по дуге, прежде чем опуститься на неё, м. Дуга уводит её за верх кадра.</summary>
        [SerializeField] private float _arcHeight = 0.5f;
        /// <summary>Длительность полёта с головы Бет обратно на голову Александра, с.</summary>
        [SerializeField] private float _returnDuration = 1.2f;

        // Корона перед камерой смотрит глазом на Бет, а на голове глаз должен смотреть вперёд.
        private const float HeadTurnAngle = 180f;

        private UIManager _uiManager;
        private FirstPersonController _player;
        private Vector3 _localCenter;
        private Transform _head;
        private Vector3 _headLocalPosition;
        private Quaternion _headLocalRotation;
        private Vector3 _headLocalScale;
        private bool _isPlaying;

        [Inject]
        private void Construct(UIManager uiManager, FirstPersonController player)
        {
            _uiManager = uiManager;
            _player = player;
        }

        private void Awake()
        {
            // Пивот меша не в центре короны: в кадре центрируем середину меша, иначе корона висела бы со смещением.
            _localCenter = GetComponent<MeshFilter>().sharedMesh.bounds.center;
            _head = transform.parent;
            _headLocalPosition = transform.localPosition;
            _headLocalRotation = transform.localRotation;
            _headLocalScale = transform.localScale;
        }

        /// <summary>Запускает полёт с головы Александра к игроку. Вызывается из взаимодействия с короной; повторный вызов ничего не делает.</summary>
        public void Play()
        {
            if (_isPlaying) return;

            _isPlaying = true;
            if (_interaction != null) _interaction.SetActive(false);
            _uiManager.BeginCutscene();
            // В режиме катсцены PlayerInteraction не обновляет подсказку наведения, и она висела бы поверх полёта.
            if (HUDController.instance != null) HUDController.instance.DisableInteractionText();
            StartCoroutine(FlyToHead(_player.View, true, _onLanded));
        }

        /// <summary>Возвращает корону с головы Бет (камеры катсцены) на голову Александра. Вызывается сигналом катсцены.</summary>
        public void ReturnToHead()
        {
            StopAllCoroutines();
            gameObject.SetActive(true);
            // При пропуске катсцены сигнал может прийти, когда Александр с короной уже выключен: тогда полёт не нужен.
            if (!gameObject.activeInHierarchy) return;
            StartCoroutine(Return());
        }

        /// <summary>Снимает корону с головы Александра и без левитации кладёт на голову Бет (камеры катсцены). Вызывается сигналом катсцены.</summary>
        public void FlyToCutsceneView()
        {
            StopAllCoroutines();
            gameObject.SetActive(true);
            if (!gameObject.activeInHierarchy) return;
            StartCoroutine(FlyToHead(_cutsceneView, false, null));
        }

        /// <summary>Прячет корону и прерывает полёт. Вызывается в конце катсцены, в том числе при её пропуске.</summary>
        public void Hide()
        {
            StopAllCoroutines();
            gameObject.SetActive(false);
        }

        private IEnumerator FlyToHead(Transform view, bool hover, UnityEvent onLanded)
        {
            // Корона на кости головы: без отцепления её тянул бы за собой аниматор Александра.
            transform.SetParent(null, true);

            // Камера на время полёта неподвижна, поэтому взгляд запоминаем один раз: шум камеры Cinemachine не должен дёргать корону.
            Vector3 viewPosition = view.position;
            Vector3 viewForward = view.forward;
            Vector3 flatForward = GetFlatForward(view);
            Vector3 headCenter = viewPosition + Vector3.up * _headHeight;
            Vector3 arcControl = headCenter + Vector3.up * _arcHeight + flatForward * _hoverDistance;

            Quaternion startRotation = transform.rotation;
            Vector3 startCenter = GetCenter();
            Vector3 riseCenter = startCenter + Vector3.up * _riseHeight;

            yield return Move(_riseDuration, t => (Vector3.Lerp(startCenter, riseCenter, t), startRotation));

            if (hover)
            {
                // Глаз (−Y) к камере, верх короны (+Z) по верху кадра.
                Quaternion hoverRotation = Quaternion.LookRotation(view.up, viewForward);
                Vector3 hoverCenter = viewPosition + viewForward * _hoverDistance;
                // Без разворота глаз на голове смотрел бы назад, на камеру: разворот по ходу полёта ставит его вперёд, как у Александра.
                Quaternion turnedHeadRotation = Quaternion.LookRotation(Vector3.up, flatForward);

                yield return Move(_approachDuration, t => (Vector3.Lerp(riseCenter, hoverCenter, t), Quaternion.Slerp(startRotation, hoverRotation, t)));

                for (float time = 0f; time < _hoverDuration; time += Time.deltaTime)
                {
                    float bob = Mathf.Sin(time * _bobFrequency * 2f * Mathf.PI) * _bobAmplitude;
                    SetPose(hoverCenter + Vector3.up * bob, hoverRotation);
                    yield return null;
                }

                // Разворот отдельным поворотом вокруг вертикали: Slerp сразу к развёрнутой позе на 180° выбирал бы сторону вращения произвольно.
                yield return Move(_crownDuration, t => (Bezier(hoverCenter, arcControl, headCenter, t),
                    Quaternion.AngleAxis(HeadTurnAngle * t, Vector3.up) * Quaternion.Slerp(hoverRotation, turnedHeadRotation, t)));
            }
            else
            {
                Quaternion headRotation = Quaternion.LookRotation(Vector3.up, -flatForward);
                yield return Move(_approachDuration, t => (Bezier(riseCenter, arcControl, headCenter, t), Quaternion.Slerp(startRotation, headRotation, t)));
            }

            gameObject.SetActive(false);
            onLanded?.Invoke();
        }

        private IEnumerator Return()
        {
            transform.SetParent(null, true);

            Vector3 flatForward = GetFlatForward(_cutsceneView);
            Vector3 startCenter = _cutsceneView.position + Vector3.up * _headHeight;
            Quaternion startRotation = Quaternion.LookRotation(Vector3.up, -flatForward);
            Vector3 arcControl = startCenter + Vector3.up * _arcHeight;

            // Голова Александра в это время движется (он встаёт и идёт), поэтому цель пересчитывается каждый кадр.
            for (float time = 0f; time < _returnDuration; time += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, time / _returnDuration);
                Quaternion targetRotation = _head.rotation * _headLocalRotation;
                Vector3 targetCenter = _head.TransformPoint(_headLocalPosition) + targetRotation * Vector3.Scale(transform.lossyScale, _localCenter);
                SetPose(Bezier(startCenter, arcControl, targetCenter, t), Quaternion.Slerp(startRotation, targetRotation, t));
                yield return null;
            }

            transform.SetParent(_head, false);
            transform.localPosition = _headLocalPosition;
            transform.localRotation = _headLocalRotation;
            // После отцепления от кости в localScale остался мировой масштаб: без возврата корона на голове выросла бы в масштаб Александра.
            transform.localScale = _headLocalScale;
        }

        private IEnumerator Move(float duration, System.Func<float, (Vector3 center, Quaternion rotation)> pose)
        {
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                (Vector3 center, Quaternion rotation) = pose(Mathf.SmoothStep(0f, 1f, time / duration));
                SetPose(center, rotation);
                yield return null;
            }
            (Vector3 endCenter, Quaternion endRotation) = pose(1f);
            SetPose(endCenter, endRotation);
        }

        private Vector3 GetCenter() => transform.TransformPoint(_localCenter);

        private void SetPose(Vector3 center, Quaternion rotation)
        {
            transform.rotation = rotation;
            transform.position = center - (transform.TransformPoint(_localCenter) - transform.position);
        }

        private static Vector3 GetFlatForward(Transform view)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.ProjectOnPlane(view.up, Vector3.up);
            return flatForward.normalized;
        }

        private static Vector3 Bezier(Vector3 a, Vector3 control, Vector3 b, float t)
        {
            return Vector3.Lerp(Vector3.Lerp(a, control, t), Vector3.Lerp(control, b, t), t);
        }
    }
}
