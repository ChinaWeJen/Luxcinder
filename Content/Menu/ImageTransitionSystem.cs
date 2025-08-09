using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.Menu
{
    /// <summary>
    /// 图片过渡效果系统
    /// </summary>
    public class ImageTransitionSystem
    {
        #region 配置参数
        /// <summary> 当前显示的图片索引 </summary>
        public int CurrentIndex { get; private set; }
        
        /// <summary> 图片资源集合 </summary>
        public List<Texture2D> Textures { get; } = new();
        
        /// <summary> 过渡持续时间(帧数) </summary>
        public int TransitionDuration = 60;
        
        /// <summary> 自动切换间隔(秒) </summary>
        public float AutoSwitchInterval = 10f;
        #endregion
        
        #region 运行时状态
        private float _timer;
        private int _fromIndex;
        private int _toIndex;
        private float _progress;
        private bool _isTransitioning;
        #endregion
        
        #region 事件系统
        /// <summary> 过渡开始事件 </summary>
        public event Action<int, int> OnTransitionBegin; 
        
        /// <summary> 过渡完成事件 </summary>
        public event Action<int> OnTransitionComplete;
        #endregion
        
        /// <summary>
        /// 初始化系统
        /// </summary>
        public ImageTransitionSystem(params Texture2D[] textures)
        {
            Textures.AddRange(textures);
        }
        
        /// <summary>
        /// 每帧更新
        /// </summary>
        public void Update(GameTime gameTime)
        {
            // 自动切换计时
            _timer += (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (_timer >= AutoSwitchInterval && !_isTransitioning && Textures.Count > 1)
            {
                StartTransition((CurrentIndex + 1) % Textures.Count);
                _timer = 0f;
            }
            
            // 过渡动画更新
            if (_isTransitioning)
            {
                _progress += 1f / TransitionDuration;
                if (_progress >= 1f)
                {
                    _progress = 1f;
                    _isTransitioning = false;
                    CurrentIndex = _toIndex;
                    OnTransitionComplete?.Invoke(CurrentIndex);
                }
            }
        }
        
        /// <summary>
        /// 手动触发过渡
        /// </summary>
        public void StartTransition(int toIndex)
        {
            if (toIndex < 0 || toIndex >= Textures.Count || toIndex == CurrentIndex)
                return;
                
            _fromIndex = CurrentIndex;
            _toIndex = toIndex;
            _progress = 0f;
            _isTransitioning = true;
            OnTransitionBegin?.Invoke(_fromIndex, _toIndex);
        }
        
        /// <summary>
        /// 基础淡入淡出渲染
        /// </summary>
        public void Draw(SpriteBatch spriteBatch, Rectangle destinationRect)
        {
            if (Textures.Count == 0) return;
            
            // 非过渡状态
            if (!_isTransitioning)
            {
                spriteBatch.Draw(Textures[CurrentIndex], destinationRect, Color.White);
                return;
            }
            
            // 过渡状态渲染
            float alphaOut = 1f - _progress;
            float alphaIn = _progress;
            
            spriteBatch.Draw(Textures[_fromIndex], destinationRect, Color.White * alphaOut);
            spriteBatch.Draw(Textures[_toIndex], destinationRect, Color.White * alphaIn);
        }
        
        /// <summary>
        /// 自定义过渡效果委托
        /// </summary>
        public delegate void TransitionEffectDelegate(
            SpriteBatch spriteBatch, 
            Texture2D fromTexture, 
            Texture2D toTexture, 
            Rectangle destinationRect, 
            float progress);
            
        /// <summary>
        /// 使用自定义过渡效果渲染
        /// </summary>
        public void DrawWithEffect(
            SpriteBatch spriteBatch, 
            Rectangle destinationRect, 
            TransitionEffectDelegate effect)
        {
            if (!_isTransitioning)
            {
                spriteBatch.Draw(Textures[CurrentIndex], destinationRect, Color.White);
                return;
            }
            
            effect(spriteBatch, Textures[_fromIndex], Textures[_toIndex], destinationRect, _progress);
        }
    }
}