using UnityEngine;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Área de clique em losango de um nó da tela Evolução (relato do desenvolvedor em 2026-10-26: o nó selecionado, aumentado
    /// e na frente, bloqueava o clique dos vizinhos). Só o losango do nó recebe o clique, e ele não cresce com o pulso da
    /// seleção (<see cref="SkillNodeWidget.SelectionScale"/>): o vizinho que o nó aumentado cobre continua clicável.
    /// Fica no objeto do botão (filho do widget), junto da imagem transparente que recebe o raycast.
    /// </summary>
    public sealed class DiamondHitArea : MonoBehaviour, ICanvasRaycastFilter
    {
        [Tooltip("Meia diagonal do losango clicável, em unidades do widget sem o pulso (o losango do sprite vai até a borda da caixa).")]
        [SerializeField, Min(1f)] float _halfDiagonal = 28f;
        [SerializeField] SkillNodeWidget _widget;

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            var rect = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, eventCamera, out Vector2 local))
                return false;
            // O ponto local encolhe quando o widget cresce: devolve à escala sem o pulso para o losango ficar do mesmo tamanho.
            float pulse = _widget != null ? _widget.SelectionScale : 1f;
            local *= pulse;
            return Mathf.Abs(local.x) + Mathf.Abs(local.y) <= _halfDiagonal;
        }
    }
}
