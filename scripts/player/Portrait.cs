using Godot;

namespace gpnt.scripts.player {
    public partial class Portrait: Control {
        private Sprite2D _body;
        private Sprite2D _head;
        private Sprite2D _headHappy;
        
        private Node2D _accessories;
        private Sprite2D _hat;
        private Sprite2D _shades;
        private Sprite2D _tie;

        private bool _atHappyPos;

        public override void _Ready() {
            _accessories = GetNode<Node2D>("Node2D/Accessories");
            
            _hat = _accessories.GetNode<Sprite2D>("Hat");
            _shades = _accessories.GetNode<Sprite2D>("Shades");
            _tie = _accessories.GetNode<Sprite2D>("Tie");

            _body = GetNode<Sprite2D>("Node2D/Body");
            _head = GetNode<Sprite2D>("Node2D/Head");
            _headHappy = GetNode<Sprite2D>("Node2D/Happy");

            SetAccessory(0, Colors.White);
        }

        public void SetAccessory(int accessoryId, Color color) {
            _hat.Visible = accessoryId == 1;
            _shades.Visible = accessoryId == 2;
            _tie.Visible = accessoryId == 3;

            _hat.Modulate = color;
            _shades.Modulate = color;
            _tie.Modulate = color;

            //Color tint = Colors.White.Lerp(color.Lightened(0.2f), 0.16f);
            //_body.Modulate = tint;
            //_head.Modulate = tint;
        }

        public void SetHappy(bool happy) {
            _head.Visible = !happy;
            _headHappy.Visible = happy;
            
            Vector2 pos = _head.GetPosition();
            Vector2 happyPos = _headHappy.GetPosition();
            Vector2 curPos = _accessories.GetPosition();
            
            Vector2 difference = pos - happyPos;
            debug.Logger.Log($"diff between pos {pos} and happy pos {happyPos} is {difference}");
            
            switch (_atHappyPos) {
                case false when happy: {
                    // rel pos from original pos
                    debug.Logger.Log("at original pos, is happy");
                    _accessories.SetPosition(curPos - difference);
                    _atHappyPos = true;
                    break;
                }
                case true when !happy: {
                    debug.Logger.Log("at happy pos, is not happy");
                    _accessories.SetPosition(curPos + difference);
                    _atHappyPos = false;
                    break;
                }
            }
        }
    }
}
