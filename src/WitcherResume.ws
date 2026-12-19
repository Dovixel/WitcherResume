// Witcher Resume - The Witcher 3 Remastered 5.x - 1.0.0-alpha (Dovixel).
// Console-style quick resume built only on stock save/load calls:
//  * resume points: a save is written when you pause, when you exit and periodically;
//  * suspend key: save + exit in one press;
//  * instant resume: the first main menu of a launch loads the newest save by itself.
// Unique QkRes prefix; no vanilla files are replaced, only chained annotations.

// ---------------------------------------------------------------- options

function QkResOpt(id : name, fallback : int) : int
{
    var value : string;
    value = theGame.GetInGameConfigWrapper().GetVarValue('QkRes', id);
    if (value == "") return fallback;
    return StringToInt(value, fallback);
}

function QkResIntervalSeconds() : float
{
    switch (QkResOpt('QkResInterval', 2))
    {
        case 1: return 300.0f;
        case 2: return 600.0f;
        case 3: return 900.0f;
        case 4: return 1800.0f;
    }
    return 0.0f;
}

function QkResNotify(key : string)
{
    theGame.GetGuiManager().ShowNotification(GetLocStringByKeyExt(key), 3.0f);
}

// ---------------------------------------------------------------- session state
// CR4Game lives for the whole launch and these fields are not saved: exactly
// what "once per launch" and "pending exit" need.

@addField(CR4Game)
var qkresBootDone : bool;
@addField(CR4Game)
var qkresBootLoad : bool;
@addField(CR4Game)
var qkresSinceSave : float;
@addField(CR4Game)
var qkresPending : int;          // 0 none, IGMActionType_Quit/CloseGame from menu, 100 suspend desktop, 101 suspend menu
@addField(CR4Game)
var qkresPendingMenu : CR4IngameMenu;
@addField(CR4Game)
var qkresBypass : bool;
@addField(CR4Game)
var qkresExitFailed : bool;
@addField(CR4Game)
var qkresInFlight : bool;

// Writes one resume point. Quick save (one slot, overwritten) by default so the
// folder never fills up; the optional autosave mode uses the stock autosave list.
@addMethod(CR4Game)
function QkResSave() : bool
{
    var slot : int;
    if (AreSavesLocked()) return false;
    if (QkResOpt('QkResSlot', 0) == 1)
    {
        SaveGame(SGT_AutoSave, -1);
    }
    else
    {
        slot = -1;
        if (GetNumSaveSlots(SGT_QuickSave) > 0) slot = 0;
        SaveGame(SGT_QuickSave, slot);
    }
    qkresSinceSave = 0.0f;
    qkresInFlight = true;
    return true;
}

@wrapMethod(CR4Game)
function OnSaveCompleted(type : ESaveGameType, succeeded : bool)
{
    var action : int;
    var menu : CR4IngameMenu;

    wrappedMethod(type, succeeded);

    qkresInFlight = false;
    if (succeeded) qkresSinceSave = 0.0f;
    if (qkresPending == 0) return true;

    action = qkresPending;
    menu = qkresPendingMenu;
    qkresPending = 0;
    qkresPendingMenu = NULL;

    if (!succeeded)
    {
        // Never exit after a failed save; the next exit request goes through untouched.
        qkresExitFailed = true;
        QkResNotify("qkres_save_failed");
        return true;
    }

    if (action == 100)
    {
        RequestExit();
    }
    else if (action == 101)
    {
        RequestEndGame();
    }
    else if (menu)
    {
        qkresBypass = true;
        menu.OnActionConfirmed(action);
        qkresBypass = false;
    }
}

// The save list is filled asynchronously at boot: retry the instant resume when it arrives.
@wrapMethod(CR4Game)
function OnGameSaveListUpdated()
{
    var menuBase : CR4MenuBase;
    var ingameMenu : CR4IngameMenu;

    wrappedMethod();

    if (qkresBootDone) return true;
    menuBase = (CR4MenuBase)(GetGuiManager().GetRootMenu());
    if (menuBase)
    {
        ingameMenu = (CR4IngameMenu)(menuBase.GetSubMenu());
        if (ingameMenu) ingameMenu.QkResTryBoot();
    }
}

// ---------------------------------------------------------------- menus

@addMethod(CR4IngameMenu)
function QkResTryBoot()
{
    var saves : array<SSavegameInfo>;

    if (!isMainMenu || panelMode || theGame.qkresBootDone) return;
    if (QkResOpt('QkResBoot', 1) == 0)
    {
        theGame.qkresBootDone = true;
        return;
    }
    if (!theGame.AreSavesInitialized()) return;      // OnGameSaveListUpdated will call again

    theGame.qkresBootDone = true;                     // one attempt per launch, never a loop
    if (theGame.GetGuiManager().GetPopup('MessagePopup')) return;   // leave stock dialogs alone
    theGame.GetRecentListSG(saves);
    if (saves.Size() == 0) return;

    theGame.qkresBootLoad = true;
    LoadLastSave(true);                               // the stock "Continue", with its mod checks
}

@wrapMethod(CR4IngameMenu)
function OnConfigUI()
{
    wrappedMethod();

    if (isMainMenu)
    {
        QkResTryBoot();
        return true;
    }
    if (panelMode || !thePlayer || !thePlayer.IsAlive()) return true;

    // Pause menu: snapshot the moment you stopped playing (at most once a minute of play).
    if (QkResOpt('QkResPause', 1) == 1 && theGame.qkresSinceSave >= 60.0f &&
        !thePlayer.IsInCombat() && !theGame.IsDialogOrCutscenePlaying())
    {
        theGame.QkResSave();
    }
}

@wrapMethod(CR4IngameMenu)
function OnActionConfirmed(action : int)
{
    var isExit : bool;

    isExit = action == IGMActionType_Quit || action == IGMActionType_CloseGame;
    if (!isExit || isMainMenu || theGame.qkresBypass || theGame.qkresExitFailed ||
        QkResOpt('QkResExit', 1) == 0 || !thePlayer || !thePlayer.IsAlive() ||
        (theGame.qkresSinceSave < 5.0f && !theGame.qkresInFlight))
    {
        wrappedMethod(action);
        return;
    }

    if (theGame.qkresPending != 0)
    {
        // Second confirmation while waiting: the player insists, exit now.
        theGame.qkresPending = 0;
        theGame.qkresPendingMenu = NULL;
        wrappedMethod(action);
        return;
    }

    theGame.qkresPending = action;
    theGame.qkresPendingMenu = this;
    if (theGame.qkresInFlight)
    {
        // The pause-menu snapshot is still being written: just wait for it.
        QkResNotify("qkres_saving_exit");
        return;
    }
    if (!theGame.QkResSave())
    {
        theGame.qkresPending = 0;
        theGame.qkresPendingMenu = NULL;
        wrappedMethod(action);                        // saves locked: exit exactly like vanilla
        return;
    }
    QkResNotify("qkres_saving_exit");
}

// ---------------------------------------------------------------- player: ticks, key, toast

@wrapMethod(W3PlayerWitcher)
function OnSpawned(spawnData : SEntitySpawnData)
{
    wrappedMethod(spawnData);
    theGame.qkresSinceSave = 0.0f;                    // a fresh load is already a resume point
    theGame.qkresExitFailed = false;
    theGame.qkresPending = 0;
    theGame.qkresPendingMenu = NULL;
    theGame.qkresInFlight = false;
    theInput.RegisterListener(this, 'OnQkResSuspend', 'QkResSuspend');
    AddTimer('QkResTick', 5.0f, true);
    if (theGame.qkresBootLoad) AddTimer('QkResToast', 1.0f, true);
}

@wrapMethod(W3PlayerWitcher)
function OnDestroyed()
{
    RemoveTimer('QkResTick');
    RemoveTimer('QkResToast');
    theInput.UnregisterListener(this, 'QkResSuspend');
    wrappedMethod();
}

@addMethod(W3PlayerWitcher)
function QkResSafeNow() : bool
{
    return thePlayer == this && IsAlive() && !IsInCombat() && !theGame.AreSavesLocked() &&
        !theGame.IsDialogOrCutscenePlaying() && !IsInNonGameplayCutscene() &&
        !theGame.IsBlackscreenOrFading() && !theGame.HasBlackscreenRequested() &&
        !theGame.IsPaused() && !theGame.GetGuiManager().IsAnyMenu();
}

@addMethod(W3PlayerWitcher)
timer function QkResTick(dt : float, id : int)
{
    var interval : float;

    // Timers stop while the game is paused, so this counts real play time only.
    theGame.qkresSinceSave += dt;
    interval = QkResIntervalSeconds();
    if (interval > 0.0f && theGame.qkresSinceSave >= interval && theGame.qkresPending == 0 && QkResSafeNow())
        theGame.QkResSave();
}

@addMethod(W3PlayerWitcher)
timer function QkResToast(dt : float, id : int)
{
    if (theGame.IsBlackscreenOrFading() || theGame.GetGuiManager().IsAnyMenu()) return;
    RemoveTimer('QkResToast');
    theGame.qkresBootLoad = false;
    if (QkResOpt('QkResToast', 1) == 1) QkResNotify("qkres_resumed");
}

@addMethod(W3PlayerWitcher)
event OnQkResSuspend(action : SInputAction)
{
    if (!IsPressed(action) || theGame.qkresPending != 0) return false;
    if (!QkResSafeNow())
    {
        QkResNotify("qkres_cannot_suspend");
        return false;
    }

    if (QkResOpt('QkResSuspend', 0) == 1) theGame.qkresPending = 101;
    else theGame.qkresPending = 100;

    // No engine pause here: if the save never reported back the game would stay frozen.
    if (!theGame.QkResSave())
    {
        theGame.qkresPending = 0;
        QkResNotify("qkres_cannot_suspend");
        return false;
    }
    QkResNotify("qkres_suspending");
}
