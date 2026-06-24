using System;
using System.Threading;
using System.Threading.Tasks;

namespace SmartTrafficController
{
    /// <summary>
    /// C# equivalent of Java's EmergencyVehicle (extends Thread).
    /// Dispatches asynchronously after a 2-second delay then triggers emergency on the signal.
    /// </summary>
    public class EmergencyVehicle
    {
        private readonly TrafficSignal _signal;

        public EmergencyVehicle(TrafficSignal signal)
        {
            _signal = signal;
        }

        /// <summary>
        /// Start the emergency vehicle simulation (equivalent to Java's Thread.start()).
        /// Waits 2 seconds then triggers emergency on the assigned signal.
        /// </summary>
        public void Dispatch()
        {
            Task.Run(() =>
            {
                Thread.Sleep(2000);   // Mirror: Thread.sleep(2000) in Java run()
                Console.WriteLine($"\n🚑 Emergency vehicle detected on {_signal.RoadName}");
                _signal.TriggerEmergency();
            });
        }
    }
}
