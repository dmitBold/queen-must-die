using FMOD.Studio;
using FMODUnity;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FMOD_Reverb_Zones : MonoBehaviour
{

    [SerializeField] private string parameterName = "Reverb_zone";
    [SerializeField] private float ReverbZoneValue;

    public EventReference AmbienceEvent;
    private static EventInstance AmbienceEventInstance;
    private static bool eventInitialized = false;


    private static int FirstCount = 0;
    private static int SecondCount = 0;
    private static int ThirdCount = 0;



    void Awake()
    {

        if (!eventInitialized)
        {

            AmbienceEventInstance = RuntimeManager.CreateInstance(AmbienceEvent);
            AmbienceEventInstance.start();
            eventInitialized = true;
        }

    }


    void OnDestroy()
    {

        if (eventInitialized)
        {
            AmbienceEventInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            AmbienceEventInstance.release();

            eventInitialized = false;
        }

        // При выгрузке сцены OnTriggerExit не приходит, а счётчики статические и параметр FMOD глобальный:
        // без сброса эхо переходит в следующую сцену. Зоны живут только вместе со сценой, поэтому сброс здесь безопасен.
        FirstCount = 0;
        SecondCount = 0;
        ThirdCount = 0;
        RuntimeManager.StudioSystem.setParameterByName(parameterName, 0);
    }

    private void OnTriggerEnter(Collider other)
    {


        if (other.CompareTag("Player"))
        {
            Debug.Log("enter");
            IncrementCounter(ReverbZoneValue);
            ApplyCurrentState();
           
        }
    }
    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            DecrementCounter(ReverbZoneValue);
            ApplyCurrentState();
               
        }
    }
    private void ApplyCurrentState()
    {
        if (SecondCount > 0)
        {
            RuntimeManager.StudioSystem.setParameterByName(parameterName, 1);
            Debug.Log("Reverb 0");

        }
        else if (ThirdCount > 0)
        {
            RuntimeManager.StudioSystem.setParameterByName(parameterName, 2);
            Debug.Log("Reverb 1");
        }
        else
        {
            RuntimeManager.StudioSystem.setParameterByName(parameterName, 0);
        }
    }

    private void IncrementCounter(float value)
    {
        switch ((int)value)
        {
            case 0: FirstCount++; break;
            case 1: SecondCount++; break;
            case 2: ThirdCount++; break;
        }
    }
    private void DecrementCounter(float value)
    {
        switch ((int)value)
        {
            case 0: if (FirstCount > 0) FirstCount--; break;
            case 1: if (SecondCount > 0) SecondCount--; break;
            case 2: if (ThirdCount > 0) ThirdCount--; break;

        }
    }

}

