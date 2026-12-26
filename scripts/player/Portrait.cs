using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;

namespace gpnt.scripts.player {
    public partial class Portrait: Control {
        private Sprite2D _body;
        private Sprite2D _head;
        private Sprite2D _headHappy;
        
        private Node2D _accessories;
        private Node2D _hatAccessories;
        private Node2D _faceAccessories;
        private Node2D _bodyAccessories;
        
        private Area2D _clickArea;

        private int _touchHappy;
        private bool _canTouch = true;
        private bool _canFuck = true;
        private bool _atHappyPos;
        
        private AudioManager _audio;

        public override void _Ready() {
            _audio = GetTree().Root.GetNode<AudioManager>("AudioManager");
            
            _accessories = GetNode<Node2D>("Node2D/Accessories");
            
            _hatAccessories = _accessories.GetNode<Node2D>("HatAccessories");
            _faceAccessories = _accessories.GetNode<Node2D>("FaceAccessories");
            _bodyAccessories = _accessories.GetNode<Node2D>("BodyAccessories");

            _body = GetNode<Sprite2D>("Node2D/Body");
            _head = GetNode<Sprite2D>("Node2D/Head");
            _headHappy = GetNode<Sprite2D>("Node2D/Happy");
            
            _clickArea = GetNode<Area2D>("Node2D/ClickArea");
            
            SetAccessories([0, 0, 0], Colors.White);
        }
        
        public override void _Input(InputEvent @event) {
            if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            if (_canTouch && IsTouchingMe(GetGlobalMousePosition())) Touch();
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
            string soundPath;
            int delay = 400;
            
            if (_canFuck && GD.Randf() < 0.1f) {
                _canFuck = false;
                _audio.PauseMusic(true);
                soundPath = "res://sound/fuck.wav";
                delay = 1500;
            } else {
                if (GD.Randf() < 0.5f) _canFuck = true;
                soundPath = $"res://sound/kaw{GD.RandRange(1, 2)}.wav";
            }
            
            AudioStream sound = GD.Load<AudioStream>(soundPath);
            _audio.PlaySound(sound);
            _canTouch = false;
            
            if (_atHappyPos) return;
            
            int call = ++_touchHappy;
            MakeHappy(true);
            
            await Task.Delay(delay);
            if (!IsInstanceValid(this)) return;
            
            _canTouch = true;
            _audio.PauseMusic(false);
            
            // if no additional calls made since touch
            if (call == _touchHappy) MakeHappy(false);
        }
        
        public void SetHappy(bool happy) {
            _touchHappy++;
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
