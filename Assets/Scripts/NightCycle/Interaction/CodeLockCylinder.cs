using System.Collections;
using UnityEngine;
using FMOD;
using FMODUnity;

namespace NightCycle
{
   
    public class CodeLockCylinder : MonoBehaviour
    {
        public int CurrentValue { get; private set; } = 1;

        [SerializeField] float rotationDuration = 0.3f;
        [SerializeField] private int segmentsCount = 3;

        private bool isRotating = false;


        // �������, ������� ���������� ��� ��������
        public System.Action OnValueChanged;


        public void Rotate()
        {
            if (isRotating) return;

            CurrentValue = (CurrentValue + 1) % segmentsCount;
            StartCoroutine(RotateRoutine());
          
                RuntimeManager.PlayOneShot("event:/Environment/Lock/Click"); // 2D-звук в фокусе сборки
            
        }

        private IEnumerator RotateRoutine()
        {
            isRotating = true;

            Quaternion startRotation = transform.localRotation;

            Quaternion endRotation = startRotation * Quaternion.Euler(0f, 360f / segmentsCount, 0f);
            float elapsed = 0;
            while (elapsed < rotationDuration)
            {
                transform.localRotation = Quaternion.Slerp(startRotation, endRotation, elapsed / rotationDuration);
                elapsed += Time.deltaTime;
                yield return null;
            }

            transform.localRotation = endRotation;
            isRotating = false;

            OnValueChanged?.Invoke();
        }
    }
}