using UnityEngine;
using FMODUnity;
using FMOD.Studio;


public class FMODLibrary_ambience:MonoBehaviour

{
    public EventReference AmbienceEvent;
    private EventInstance Ambienceinstance;

    private void Start()
    {
        Ambienceinstance = RuntimeManager.CreateInstance(AmbienceEvent);
        Ambienceinstance.start();   

    }
    private void OnDestroy()
    {
        Ambienceinstance.release();
    }

}
