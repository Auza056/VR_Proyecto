using System;
using UnityEngine;
namespace HospitalVR.Learning
{
    [Serializable] public class ManualPage
    {
        public string title;
        [TextArea(3,8)] public string instruction;
        public int illustration;
    }
    [CreateAssetMenu(menuName="Hospital VR/Contenido educativo")]
    public sealed class TrainingContent : ScriptableObject
    {
        [TextArea] public string scope="Es una práctica: los mandos no miden la fuerza ni qué tan hondo comprimes. No es una evaluación médica.";
        [TextArea] public string instructorReview="Antes de usarlo en una clase, un instructor debe revisar los pasos de reconocimiento, la llamada de ayuda, el DEA, el número de emergencias y la accesibilidad.";
        public string location="Recepción de la universidad, entrada principal, planta baja";
        public string contrastLocation="Sala de descanso de la universidad, caso B, habitación 3";
        public string emergencyLabel="Emergencias (simulación)";
        public ManualPage[] pages;
    }
}
