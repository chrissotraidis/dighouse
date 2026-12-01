namespace Dighouse;

/// The first-project tutorial: six steps on a site everyone knows. Each step is one sentence and one control to press,
/// and the control wears a ring. Where it stands is worked out from the project itself, so leaving and coming back,
/// or quitting the app, resumes at the same step.
public static partial class Tutorial
{
    /// The control a step points at.
    public enum Target { Start, Create, GetTerrain, Screen, Records, Notes, Review, Record }

    /// Working: the agent is at work and there is nothing to press.
    public sealed record Step(int Number, string Title, string Words, Target? Target = null, bool Working = false, bool Done = false);

    public const int Count = 6;
}

public sealed partial class AppState
{
    bool tutorialOn = Settings.Shared.Bool("tutorialOn"), tutorialDone = Settings.Shared.Bool("tutorialDone");
    string? tutorialProject = Settings.Shared.String("tutorialProject");
    int tutorialReached = Settings.Shared.Int("tutorialReached");

    /// The first-project tutorial is running.
    public bool TutorialOn
    {
        get => tutorialOn;
        set { if (Set(ref tutorialOn, value)) Settings.Shared.Set("tutorialOn", value); }
    }
    public string? TutorialProject
    {
        get => tutorialProject;
        set { if (Set(ref tutorialProject, value)) Settings.Shared.Set("tutorialProject", value); }
    }
    public int TutorialReached
    {
        get => tutorialReached;
        set { if (Set(ref tutorialReached, value)) Settings.Shared.Set("tutorialReached", value); }
    }
    public bool TutorialDone
    {
        get => tutorialDone;
        set { if (Set(ref tutorialDone, value)) Settings.Shared.Set("tutorialDone", value); }
    }

    /// The step the tutorial is on, or null when it is not showing: it is off, or another page or project is open.
    public Tutorial.Step? TutorialStep
    {
        get
        {
            if (!TutorialOn) return null;
            if (TutorialProject is not { } path || !File.Exists(Path.Combine(path, "PROJECT.md")))
            {
                if (Route != Route.NewProject || DraftProject.Id != Tutorial.Point.Id) return null;
                return new(1, "Choose the place",
                           "Start with a place everyone knows: Serpent Mound in Ohio. Its name, question and area are filled in. Press Create project.",
                           Tutorial.Target.Create);
            }
            if (Route != Route.Chat || Store.Current?.Path != path) return null;
            var working = Chat.Running;
            var unscreened = Store.Tiles.Count(t => t.Status == "unscreened");
            if (Store.Candidates.Any(c => c.Decisions.Count > 0))
            {
                return new(6, "Done",
                           "That was a whole search: the ground, the tiles, a find, its record and your decision. Next, try a place nobody has checked, from Home.",
                           Done: true);
            }
            if (Store.Tiles.Count == 0)
            {
                return working
                    ? new(2, "Get the ground", "The agent is downloading the laser scans and taking the trees away. It takes about a minute.", Working: true)
                    : new(2, "Get the ground", "The agent downloads the laser scans for this spot and takes the trees away. Press Get the ground.", Tutorial.Target.GetTerrain);
            }
            if (working && TutorialReached < 4)
            {
                return new(3, "Look at the tiles",
                           unscreened > 0 || Store.Candidates.Count == 0 ? "The agent is looking at each tile for shapes people built. Its steps show in the chat."
                               : "The agent marked a find and is checking it. Wait for it to finish.", Working: true);
            }
            if (unscreened > 0)
            {
                return new(3, "Look at the tiles",
                           "The ground is cut into squares called tiles. The agent looks at each one for shapes people built. Press Next: Look at the tiles, at the top.",
                           Tutorial.Target.Screen);
            }
            if (Store.Candidates.Count == 0)
            {
                return new(3, "Look at the tiles",
                           "The agent looked at every tile and marked nothing this time. Type: look at the tiles again and mark the winding bank.");
            }
            switch (Math.Max(TutorialReached, 4))
            {
                case 4:
                    return new(4, "Open the find", "The agent marked a find. Press Records to see its pictures and how it was checked.", Tutorial.Target.Records);
                case 5:
                    return new(5, "Read the research record",
                               "Everything looked at and read is written in the research record, so anyone can pick this project up. Press Notes.", Tutorial.Target.Notes);
                default:
                    if (Reviewing)
                        return new(6, "Make a decision", "Check the suggestion against the pictures. Then record what you think the find is.", Tutorial.Target.Record);
                    return Tab == WorkTab.Records
                        ? new(6, "Make a decision", "Now make the call yourself: a person decides, never the agent. Press Decide.", Tutorial.Target.Review)
                        : new(6, "Make a decision", "Read the top of the record. Then go back to Records to decide what the find is.", Tutorial.Target.Records);
            }
        }
    }

    /// The control that wears the ring now. On Home, before the tutorial has begun, that is its own card.
    public Tutorial.Target? TutorialTarget
    {
        get
        {
            if (TutorialStep is { } step) return step.Target;
            return Route == Route.Home && OffersTutorial && !TutorialOn ? Tutorial.Target.Start : null;
        }
    }

    /// Whether Home offers the tutorial: to someone with no project or only their first, and to anyone part-way through it.
    public bool OffersTutorial => !TutorialDone && (Store.Projects.Count < 2 || TutorialProject is not null);

    /// Begin the tutorial, or carry on from where it was left.
    public void StartTutorial()
    {
        ShowWelcome = false;
        if (TutorialDone) { TutorialProject = null; TutorialReached = 0; TutorialDone = false; }
        TutorialOn = true;
        if (TutorialProject is { } path && File.Exists(Path.Combine(path, "PROJECT.md")))
        {
            Store.Register(path);
            if (Store.Projects.FirstOrDefault(p => p.Path == path) is { } project) Open(project);
        }
        else
        {
            TutorialProject = null;
            TutorialReached = 0;
            StartProject(Tutorial.Point);
        }
    }

    /// Move the tutorial on when the person has done what the step asked. Called whenever the project or the page changes.
    public void AdvanceTutorial()
    {
        if (!TutorialOn || TutorialProject is not { } path || Store.Current?.Path != path) return;
        var found = Store.Tiles.Count > 0 && !Store.Tiles.Any(t => t.Status == "unscreened") && Store.Candidates.Count > 0 && !Chat.Running;
        if (TutorialReached < 4 && found)
        {
            TutorialReached = 4;
            Tab = WorkTab.Map;   // so that pressing Records is the person's own step
        }
        else if (TutorialReached == 4 && Tab == WorkTab.Records) TutorialReached = 5;
        else if (TutorialReached == 5 && Tab == WorkTab.Notes)
        {
            TutorialReached = 6;
            NotesPart = "record";
        }
        if (Store.Candidates.Any(c => c.Decisions.Count > 0)) TutorialDone = true;
    }
}
