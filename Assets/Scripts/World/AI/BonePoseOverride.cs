using System;
using UnityEngine;

/// <summary>
/// Пока компонент включён, после анимации ставит костям заданные локальные повороты, например поворачивает голову
/// персонажа к камере в катсцене. Включается событием сцены; Multi-Aim головы на это время нужно выключить.
/// </summary>
public class BonePoseOverride : MonoBehaviour
{
    [Serializable]
    private struct BoneRotation
    {
        /// <summary>Кость, которой задаётся поворот.</summary>
        public Transform Bone;

        /// <summary>Локальный поворот кости (относительно родителя) в градусах.</summary>
        public Vector3 LocalEuler;
    }

    /// <summary>Кости и их локальные повороты. Порядок важен: родительские кости раньше дочерних.</summary>
    [SerializeField] private BoneRotation[] _bones;

    // LateUpdate идёт после аниматора и Animation Rigging, поэтому поворот не перезаписывается анимацией.
    private void LateUpdate()
    {
        foreach (BoneRotation entry in _bones)
        {
            if (entry.Bone != null) entry.Bone.localRotation = Quaternion.Euler(entry.LocalEuler);
        }
    }
}
