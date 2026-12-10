using Godot;

namespace gpnt.scripts.player {
    public partial class Portrait: Control {
        private Sprite2D _hat;
        private Sprite2D _shades;
        private Sprite2D _tie;
        
        public override void _Ready() {
            _hat = GetNode<Sprite2D>("Node2D/Hat");
            _shades = GetNode<Sprite2D>("Node2D/Shades");
            _tie = GetNode<Sprite2D>("Node2D/Tie");

            SetAccessory(0, Colors.White);
        }
        
        public void SetAccessory(int accessoryId, Color color) {
            _hat.Visible = accessoryId == 1;
            _shades.Visible = accessoryId == 2;
            _tie.Visible = accessoryId == 3;

            _hat.Modulate = color;
            _shades.Modulate = color;
            _tie.Modulate = color;
        }
    }
}