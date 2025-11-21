using System.Collections.Generic;
using GlobalEnums;
using Modding;
using UnityEngine;

namespace NoMapUI
{
    public class NoMapUI : Mod
    {
        public override string GetVersion() => "1.1.3";

        private GameObject quickMapObj;
        private PlayMakerFSM mapFsm;
        private bool wasOnGround;

        private readonly HashSet<string> benchAnimations = new HashSet<string>
        {
            "Sit",
            "Sit Fall Asleep",
            "Wake To Sit",
            "Sit Map Open",
            "Sit Map Close",
            "Get Off"
        };

        private readonly HashSet<string> quickMapStates = new HashSet<string>
        {
            "Open Map",
            "Map Idle",
            "Button Down Check",
            "Button Still Down?",
            "Walk Left",
            "Walk Right"
        };

        public override void Initialize()
        {
            On.GameMap.SetupMap += HideQuickMapAlways;
            ModHooks.AfterSavegameLoadHook += ForceMapUnlock;
            On.PlayerData.HasMapForScene += AlwaysHasMapForScene;
            ModHooks.HeroUpdateHook += HandleQuickMapBehavior;
        }

        private void HideQuickMapAlways(On.GameMap.orig_SetupMap orig, GameMap self, bool worldMap)
        {
            orig(self, worldMap);

            if (quickMapObj == null)
                quickMapObj = GameObject.Find("Quick Map");

            if (quickMapObj != null)
                quickMapObj.SetActive(false);
        }

        private void ForceMapUnlock(SaveGameData data)
        {
            var pd = PlayerData.instance;
            if (pd != null)
            {
                pd.hasMap = true;
                pd.corniferIntroduced = true;
            }
        }

        private bool AlwaysHasMapForScene(On.PlayerData.orig_HasMapForScene orig, PlayerData self, string sceneName)
        {
            return true;
        }

        private void HandleQuickMapBehavior()
        {
            var hero = HeroController.instance;
            if (hero == null) return;

            var input = GameManager.instance?.inputHandler?.inputActions;
            if (input == null) return;

            if (mapFsm == null)
                mapFsm = hero.gameObject.LocateMyFSM("Map Control");

            var animator = hero.gameObject.GetComponent<tk2dSpriteAnimator>();
            bool blockQuickMap = animator != null && animator.CurrentClip != null && benchAnimations.Contains(animator.CurrentClip.name);
            if (blockQuickMap)
            {
                wasOnGround = hero.cState.onGround;
                return;
            }

            bool quickMapHeld = input.quickMap.IsPressed;

            if (quickMapHeld && hero.CanQuickMap() && mapFsm != null && mapFsm.ActiveStateName == "Inactive")
            {
                mapFsm.SendEvent("BUTTON DOWN");
            }

            if (quickMapHeld)
            {
                BlockInputs(input);
            }

            bool quickMapActive = mapFsm != null && mapFsm.ActiveStateName != null && quickMapStates.Contains(mapFsm.ActiveStateName);

            if (quickMapActive)
            {
                HandleJump(input, hero);
            }

            if (quickMapHeld && hero.cState.jumping)
            {
                Modding.Logger.Log($"[NoMapUI] Jump: quickMapHeld: {quickMapHeld}, CanQuickMap: {hero.CanQuickMap()}, Map Control: {mapFsm?.ActiveStateName ?? "null"}, onGround: {hero.cState.onGround}, Animation: {(animator?.CurrentClip?.name ?? "null")}");
            }

            ReapplyQuickMapEffects(hero, input, quickMapHeld, quickMapActive);
        }

        private void BlockInputs(HeroActions input)
        {
            input.attack.ClearInputState();
            input.cast.ClearInputState();
            input.dash.ClearInputState();
        }

        private void HandleJump(HeroActions input, HeroController hero)
        {
            if (input.jump.WasPressed && CanJump(hero))
            {
                var rb = hero.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.velocity = new Vector2(rb.velocity.x, hero.JUMP_SPEED);
                    hero.cState.jumping = true;
                }
            }
        }

        private bool CanJump(HeroController hero)
        {
            bool canJump = hero.hero_state != ActorStates.no_input &&
                           !hero.cState.onConveyor &&
                           !hero.cState.dashing &&
                           !hero.cState.backDashing &&
                           !hero.cState.attacking &&
                           !hero.cState.recoiling &&
                           !hero.cState.transitioning &&
                           !hero.cState.hazardDeath &&
                           !hero.cState.hazardRespawning &&
                           !hero.cState.recoilFrozen &&
                           hero.cState.onGround;

            return canJump;
        }

        private void ReapplyQuickMapEffects(HeroController hero, HeroActions input, bool quickMapHeld, bool quickMapActive)
        {
            bool isOnGround = hero.cState.onGround;
            if (!wasOnGround && isOnGround && quickMapHeld && !quickMapActive && hero.CanQuickMap() && mapFsm != null)
            {
                mapFsm.SendEvent("BUTTON DOWN");
            }

            wasOnGround = isOnGround;
        }
    }
}