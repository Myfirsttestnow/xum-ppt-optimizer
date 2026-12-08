using System;
using System.IO;
using System.Runtime.InteropServices;

namespace PptFontes
{
    public static class PowerPointSlideNavigator
    {
        public static void Show(string path, int slide)
        {
            if (slide < 1) throw new ArgumentOutOfRangeException("slide", "Escolha um slide válido.");
            path = Path.GetFullPath(path);
            if (!File.Exists(path)) throw new FileNotFoundException("A apresentação não foi encontrada.", path);
            object app = null, presentations = null, presentation = null, windows = null, window = null, view = null, slides = null;
            bool created = false;
            try
            {
                try { app = Marshal.GetActiveObject("PowerPoint.Application"); }
                catch (COMException)
                {
                    var type = Type.GetTypeFromProgID("PowerPoint.Application");
                    if (type == null) throw new InvalidOperationException("Instale o PowerPoint desktop para abrir o slide da fonte.");
                    app = Activator.CreateInstance(type); created = true;
                }
                dynamic ppt = app; presentations = ppt.Presentations; dynamic decks = presentations;
                for (int i = 1; i <= (int)decks.Count; i++)
                {
                    object candidate = decks[i]; dynamic deck = candidate;
                    bool same = false;
                    try { same = string.Equals(Path.GetFullPath((string)deck.FullName), path, StringComparison.OrdinalIgnoreCase); }
                    catch (Exception) { }
                    if (same) { presentation = candidate; break; }
                    Release(candidate);
                }
                if (presentation == null)
                {
                    int oldSecurity = (int)ppt.AutomationSecurity;
                    try
                    {
                        ppt.AutomationSecurity = 3; // Force-disable macros while opening this presentation.
                        presentation = decks.Open(path, -1, 0, -1); // Read-only, original identity, visible window.
                    }
                    finally { ppt.AutomationSecurity = oldSecurity; }
                }
                ppt.Visible = -1; dynamic selected = presentation;
                slides = selected.Slides; dynamic slideList = slides;
                if (slide > (int)slideList.Count) throw new InvalidOperationException("O slide não existe na apresentação aberta. Analise o PPT novamente.");
                windows = selected.Windows; dynamic windowList = windows;
                if ((int)windowList.Count == 0) throw new InvalidOperationException("Abra esta apresentação no modo Normal do PowerPoint e tente novamente.");
                window = windowList[1]; dynamic active = window; active.Activate();
                view = active.View; dynamic currentView = view; currentView.GotoSlide(slide);
            }
            finally
            {
                if (created && presentation == null && app != null) try { ((dynamic)app).Quit(); } catch (Exception) { }
                Release(view); Release(window); Release(windows); Release(slides); Release(presentation); Release(presentations); Release(app);
            }
        }
        static void Release(object value) { if (value != null && Marshal.IsComObject(value)) try { Marshal.ReleaseComObject(value); } catch (Exception) { } }
    }
}
