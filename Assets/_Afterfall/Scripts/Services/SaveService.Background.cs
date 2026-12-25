using System;
using System.Threading.Tasks;
using Afterfall.Domain.Events;
using Afterfall.Persistence;

namespace Afterfall.Services
{
    // Saving without a stall: the picture of the world is taken at once, turning it into a file happens on another thread.
    public sealed partial class SaveService
    {
        private sealed class Written
        {
            public GameSession Session;
            public string Slot;
            public Task Work;
        }

        private Written _writing;

        /// <summary>A save is on its way to the disk.</summary>
        public bool Writing => _writing != null;

        /// <summary>
        /// Saves the world as it is now while the game goes on. False when it could not even begin;
        /// <see cref="SaveCompleted"/> follows from <see cref="Poll"/> when the file is written, or could not be.
        /// </summary>
        public bool SaveInBackground(GameSession session, string slot, double playtimeSeconds)
        {
            // One at a time, in order: the next autosave slot is chosen by what is on the disk.
            Finish();
            if (session.GameOver) return false;
            try
            {
                slot = SlotFor(session, slot);
                session.World.Metrics.Saves++;
                SaveFile picture = DetachedSave.Capture(session.World, slot, playtimeSeconds);
                string target = slot;
                _writing = new Written { Session = session, Slot = slot, Work = Task.Run(() => _store.Write(target, SaveSerializer.Write(picture))) };
                return true;
            }
            catch (Exception ex)
            {
                Tell(session, slot, ex);
                return false;
            }
        }

        /// <summary>Announces a finished save; called every frame, on the thread that runs the simulation.</summary>
        public void Poll()
        {
            if (_writing != null && _writing.Work.IsCompleted) Finish();
        }

        /// <summary>Waits for the save under way: before another one, before loading or deleting, and before leaving.</summary>
        public void Finish()
        {
            Written w = _writing;
            if (w == null) return;
            _writing = null;
            Exception failure = null;
            try
            {
                w.Work.GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            Tell(w.Session, w.Slot, failure);
        }

        private static string Tell(GameSession session, string slot, Exception failure)
        {
            string message = failure == null ? Saved(slot) : "Save failed: " + failure.Message;
            session.Events.Publish(new SaveCompleted(slot, failure == null, message));
            return message;
        }
    }
}
