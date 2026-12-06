namespace RatkinFacePlaybackTest;

// Six bits per context store the last composited clip plus one. Zero means unseen.
internal struct PopupVariants {
    internal const int Affection=57;
    private ulong history;
    private static int Slot(int reason) => reason switch { 6 => 0, 16 => 6, 24 => 12, Affection => 18, 33 => 24, 36 => 30, 14 => 36, _ => -1 };
    internal int Choose(int reason,int pawn,int tick) {
        int shift=Slot(reason);
        if(shift<0)return reason;
        int first=reason==Affection?18:reason;
        int other=reason switch {6=>29,Affection=>22,33=>22,36=>26,14=>15,_=>26};
        int last=(int)((history>>shift)&63)-1;
        if(last==first)return other;
        if(last==other)return first;
        uint seed=unchecked((uint)pawn*2654435761u ^ (uint)tick*2246822519u ^ (uint)reason);
        return ((seed^(seed>>16))&1)==0?first:other;
    }
    internal void AfterDraw(int reason,int clip,bool social) {
        if(!social || reason is Affection or 33)Shown(reason,clip);
    }
    internal void Shown(int reason,int clip) {
        int shift=Slot(reason);
        if(shift>=0)history=(history&~(63ul<<shift))|((ulong)(clip+1)<<shift);
    }
}

internal struct CombatPopupEpisode {
    private int previousWeapon;
    private bool observedWeapon, previouslyHeld, previouslyDrafted, active;
    internal bool Observe(int weapon,bool observed,bool held,bool reloading,bool drafted,bool attacking) {
        bool drawn=observed && observedWeapon && weapon>=0 && weapon==previousWeapon &&
                   held && !previouslyHeld && !reloading && drafted;
        bool enteredDraft=drafted && !previouslyDrafted;
        if(!drafted && !attacking)active=false;
        if(enteredDraft || attacking || drawn)active=true;
        previouslyDrafted=drafted;
        previousWeapon=weapon;observedWeapon=observed;previouslyHeld=held;
        return active;
    }
}
