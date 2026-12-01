using Frontier.Stage;

namespace Frontier.Entities
{
    /// <summary>
    /// 攻撃・スキルの使用時などに、キャラクターを対象の方へ向き直らせる共通処理です。
    /// キャラクターが移動の途中であっても向きがずれないよう、相手の座標ではなく相手の居るタイルの位置を基準とします。
    /// </summary>
    public static class CharacterFacing
    {
        /// <summary>
        /// 指定したタイルの方へ向き直らせます。
        /// タイルが無効な場合や、自身の居るタイルである場合は、向く方向が定まらないため向きを変えません
        /// </summary>
        public static void FaceTile( Character character, int tileIndex, StageController stageCtrl )
        {
            if( tileIndex < 0 || tileIndex == character.BattleParams.TmpParam.CurrentTileIndex ) { return; }

            character.RotateToPosition( stageCtrl.GetTileStaticData( tileIndex ).CharaStandPos );
        }

        /// <summary>
        /// 対象のキャラクターの方へ向き直らせます。
        /// 対象がいない場合や、対象が自身である場合(回復等)は向きを変えません
        /// </summary>
        public static void FaceCharacter( Character character, Character target, StageController stageCtrl )
        {
            if( target == null ) { return; }

            FaceTile( character, target.BattleParams.TmpParam.CurrentTileIndex, stageCtrl );
        }

        /// <summary>
        /// 2体のキャラクターを向かい合わせます
        /// </summary>
        public static void FaceEachOther( Character characterA, Character characterB, StageController stageCtrl )
        {
            FaceCharacter( characterA, characterB, stageCtrl );
            FaceCharacter( characterB, characterA, stageCtrl );
        }
    }
}
