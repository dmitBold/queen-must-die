using FMOD.Studio;
using FMODUnity;

using UnityEngine;


public class FMOD_common_3d_event : MonoBehaviour
{
    public EventReference CommonEvent;
    private EventInstance CommonInstance;

    void Awake()
    {
        CommonInstance = RuntimeManager.CreateInstance(CommonEvent);
        RuntimeManager.AttachInstanceToGameObject(CommonInstance, gameObject);
        CommonInstance.start();
        CommonInstance.release();
    } 
}
