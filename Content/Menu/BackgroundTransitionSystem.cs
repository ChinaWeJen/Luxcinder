using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

namespace Luxcinder.Content.Menu
{
    public class BackgroundTransitionSystem
    {
        private readonly Asset<Texture2D>[] _textures;
        private int _currentIndex;
        private int _nextIndex;
        private float _transitionProgress;
        private readonly float _transitionDuration;
        private float _staticTimer;

        public BackgroundTransitionSystem(Asset<Texture2D>[] textures, float transitionDuration, int v)
        {
            _textures = textures;
            _transitionDuration = transitionDuration;
            _currentIndex = 0;
            _nextIndex = 1;
        }

        public void Update()
        {
            if (_staticTimer > 0f)
            {
                _staticTimer -= 1f / 60f;
                return;
            }

            _transitionProgress += 1f / _transitionDuration;
            if (_transitionProgress >= 1f)
            {
                _currentIndex = _nextIndex;
                _nextIndex = (_nextIndex + 1) % _textures.Length;
                _transitionProgress = 0f;
                _staticTimer = 13f;
            }
        }

        public void Draw(SpriteBatch spriteBatch)
        {
            var currentTexture = _textures[_currentIndex].Value;
            var nextTexture = _textures[_nextIndex].Value;
            
            float xScale = (float)Main.screenWidth / currentTexture.Width;
            float yScale = (float)Main.screenHeight / currentTexture.Height;
            float scale = Math.Max(xScale, yScale);

            spriteBatch.Draw(currentTexture, Vector2.Zero, null, 
                Color.White * (1f - _transitionProgress), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                
            spriteBatch.Draw(nextTexture, Vector2.Zero, null, 
                Color.White * _transitionProgress, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }
    }
}