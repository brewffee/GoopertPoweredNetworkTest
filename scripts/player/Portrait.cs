using Godot;

namespace gpnt.scripts.player {
    public partial class Portrait: Control {
        private Sprite2D _hat;
        private Sprite2D _shades;
        private Sprite2D _tie;
        
        private Sprite2D _body;
        private Sprite2D _head;
        
        public override void _Ready() {
            _hat = GetNode<Sprite2D>("Node2D/Hat");
            _shades = GetNode<Sprite2D>("Node2D/Shades");
            _tie = GetNode<Sprite2D>("Node2D/Tie");
            
            _body = GetNode<Sprite2D>("Node2D/Body");
            _head = GetNode<Sprite2D>("Node2D/Head");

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
    }
}