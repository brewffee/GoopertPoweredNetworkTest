using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;

namespace gpnt.scripts.player {
    [Tool] // todo: temporary
    public partial class Portrait: Control {
        private Sprite2D _body;
        private Sprite2D _head;
        private Sprite2D _headHappy;
        
        private Node2D _accessories;
        private Node2D _hatAccessories;
        private Node2D _faceAccessories;
        private Node2D _bodyAccessories;
        
        private Sprite2D _eyesL;
        private Sprite2D _eyesR;
        
        private Area2D _clickArea;

        public PlayerData Player;
        public PlayerCard[] Others;

        private bool _canTouch = true;
        private bool _canFuck;
        private bool _atHappyPos;
        private bool _touched;
        
        public override void _Ready() {
            if (Engine.IsEditorHint()) return;
            _accessories = GetNode<Node2D>("Node2D/Accessories");
            
            _hatAccessories = _accessories.GetNode<Node2D>("HatAccessories");
            _faceAccessories = _accessories.GetNode<Node2D>("FaceAccessories");
            _bodyAccessories = _accessories.GetNode<Node2D>("BodyAccessories");
            
            _eyesL = _accessories.GetNode<Sprite2D>("EyesL");
            _eyesR = _accessories.GetNode<Sprite2D>("EyesR");

            _body = GetNode<Sprite2D>("Node2D/Body");
            _head = GetNode<Sprite2D>("Node2D/Head");
            _headHappy = GetNode<Sprite2D>("Node2D/Happy");
            
            _clickArea = GetNode<Area2D>("Node2D/ClickArea");
            
            SetAccessories([0, 0, 0], Colors.White);
        }
        
        public override void _Input(InputEvent @event) {
            if (!IsVisibleInTree()) return;
            if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            if (!Gpnt.Fucking && _canTouch && IsTouchingMe(GetGlobalMousePosition())) Touch();
        }
        
        private bool IsTouchingMe(Vector2 position) {
            PhysicsPointQueryParameters2D query = new() {
                Position = position, CollideWithAreas = true, CollideWithBodies = false, CollisionMask = 1
            };
            
            Array<Dictionary> results = GetWorld2D().DirectSpaceState.IntersectPoint(query);
            
            return results.Any(result => result["collider"].AsGodotObject() == _clickArea);
        }
        
        public void SetAccessories(Array<int> accessoryIds, Color color) {
            SetAccessory(_hatAccessories, accessoryIds[0], color);
            SetAccessory(_faceAccessories, accessoryIds[1], color);
            SetAccessory(_bodyAccessories, accessoryIds[2], color);
        }
        
        private static void SetAccessory(Node2D container, int accessoryId, Color color) {
            int selected = accessoryId - 1;
            
            for (int i = 0; i < container.GetChildCount(); i++) {
                CanvasItem accessory = container.GetChild<CanvasItem>(i);
                
                accessory.Visible = i == selected;
                accessory.Modulate = color;
            }
        }
        
        private async void Touch() {
            bool triggerFuck = _canFuck && GD.Randf() < 0.1f;
            int delay = triggerFuck ? 1800 : 400;
            
            if (triggerFuck) {
                Fuck();
            } else {
                if (GD.Randf() < 0.5f) _canFuck = true;
                Gpnt.AudioManager.PlaySound($"kaw{GD.RandRange(1, 2)}");
            }
            
            _canTouch = false;
            
            _touched = !_atHappyPos;
            if (_touched) MakeHappy(true);
            
            await Task.Delay(delay);
            if (triggerFuck) Fuck(false);
            
            if (!IsInstanceValid(this)) return;
            
            _canTouch = true;
            
            // if no additional calls made since touch
            if (!_touched) return;
            _touched = false;
            MakeHappy(false);
        }

        private void Fuck(bool fucking = true) {
            Gpnt.Fucking = fucking;
            Gpnt.AudioManager.PauseMusic(fucking);
            
            foreach (PlayerCard other in Others) {
                Gpnt.Logger.Log(other?.ToString() ?? "null other");
                Gpnt.Logger.Log(other?.GetPortrait()?.ToString() ?? "null other portrait");
                Gpnt.Logger.Log(Player?.ToString() ?? "null player");
                other.GetPortrait().SetEyes(fucking, Player.Slot);
            }
            
            if (!fucking) return;
            _canFuck = false;
            Gpnt.AudioManager.PlaySound("fuck");
        }
        
        public void SetEyes(bool eyes, int slot) {
            if (Player == null) return;
            
            if (eyes) {
                if (slot < Player.Slot) {
                    _eyesL.Visible = true;
                }
                else _eyesR.Visible = true;
            } else {
                _eyesL.Visible = false;
                _eyesR.Visible = false;
            }
        }

        public void SetHappy(bool happy) {
            _touched = false;
            MakeHappy(happy);
        }
        
        private void MakeHappy(bool happy) {
            _head.Visible = !happy;
            _headHappy.Visible = happy;
            
            if (_atHappyPos == happy) return;
            
            Vector2 pos = _head.GetPosition();
            Vector2 happyPos = _headHappy.GetPosition();
            Vector2 curPos = _accessories.GetPosition();
            
            Vector2 diff = pos - happyPos;
           _accessories.SetPosition(curPos + (happy ? -diff : diff));
           _atHappyPos = happy;
        }
    }
}
