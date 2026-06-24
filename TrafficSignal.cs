using System;
using System.Threading;
using System.Threading.Tasks;

namespace SmartTrafficController
{
    /// <summary>
    /// C# equivalent of Java's TrafficSignal (extends Thread).
    /// Uses Task.Run + CancellationToken instead of Java threads.
    /// Thread synchronization uses lock + Monitor instead of synchronized/wait/notify.
    /// </summary>
    public class TrafficSignal
    {
        // Equivalent to Java's static final Object junctionLock
        private static readonly object JunctionLock = new();

        // Pause monitor object – equivalent to Java's synchronized(this) { wait(); }
        private readonly object _pauseLock = new();

        private volatile bool _emergency = false;
        private volatile bool _paused    = false;
        private volatile bool _running   = true;

        private readonly string _roadName;
        private readonly Action<string, string> _onUpdate;   // callback → TrafficUI.UpdateSignal
        private readonly CancellationTokenSource _cts = new();

        public string RoadName    => _roadName;
        public string CurrentState { get; private set; } = "RED";
        public bool   IsPaused    => _paused;

        public TrafficSignal(string roadName, Action<string, string> onUpdate)
        {
            _roadName = roadName;
            _onUpdate = onUpdate;
        }

        // ── Public API (mirrors Java's synchronized methods) ────────────────

        /// <summary>Trigger emergency mode – this road gets 5 s GREEN.</summary>
        public void TriggerEmergency()
        {
            _emergency = true;
        }

        /// <summary>Pause cycling – road holds current state.</summary>
        public void PauseSignal()
        {
            _paused = true;
        }

        /// <summary>Resume cycling after a pause.</summary>
        public void ResumeSignal()
        {
            lock (_pauseLock)
            {
                _paused = false;
                Monitor.PulseAll(_pauseLock);   // equivalent to Java notify()
            }
        }

        /// <summary>Start the signal thread (equivalent to Java Thread.start()).</summary>
        public void Start()
        {
            Task.Run(() => Run(_cts.Token));
        }

        /// <summary>Stop the signal thread cleanly.</summary>
        public void Stop()
        {
            _running = false;
            _cts.Cancel();
            // Unblock if paused so the task can exit
            lock (_pauseLock)
            {
                Monitor.PulseAll(_pauseLock);
            }
        }

        // ── Internal run loop ───────────────────────────────────────────────

        private void Run(CancellationToken token)
        {
            try
            {
                while (_running && !token.IsCancellationRequested)
                {
                    // Pause handling (mirrors Java: synchronized(this) { while(paused) wait(); })
                    lock (_pauseLock)
                    {
                        while (_paused && _running)
                        {
                            Monitor.Wait(_pauseLock, 150);
                        }
                    }

                    if (!_running || token.IsCancellationRequested)
                        break;

                    // Junction lock – only one road active at a time
                    lock (JunctionLock)
                    {
                        if (_emergency)
                        {
                            Update("EMERGENCY");
                            Thread.Sleep(5000);
                            _emergency = false;

                            // Auto-resume all (controller will handle UI, but signal resumes itself)
                            continue;
                        }

                        Update("GREEN");
                        Thread.Sleep(3000);

                        Update("YELLOW");
                        Thread.Sleep(1000);

                        Update("RED");
                        Thread.Sleep(2000);
                    }

                    Thread.Sleep(300);
                }
            }
            catch (ThreadInterruptedException) { /* clean exit */ }
            catch (OperationCanceledException) { /* clean exit */ }
            finally
            {
                if (_running)
                    Update("STOPPED");
            }
        }

        private void Update(string state)
        {
            CurrentState = state;
            _onUpdate?.Invoke(_roadName, state);
        }
    }
}
