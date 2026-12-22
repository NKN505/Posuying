/////////////////////////////////////////////////////////////////////////////////////////////////////
//
// Audiokinetic Wwise generated include file. Do not edit.
//
/////////////////////////////////////////////////////////////////////////////////////////////////////

#ifndef __WWISE_IDS_H__
#define __WWISE_IDS_H__

#include <AK/SoundEngine/Common/AkTypes.h>

namespace AK
{
    namespace EVENTS
    {
        static const AkUniqueID PLAY_AMBIENCE_CITY = 4265630256U;
        static const AkUniqueID PLAY_BODY_IMPACT = 1420097335U;
        static const AkUniqueID PLAY_ESCOPETA_DISPARO = 618563445U;
        static const AkUniqueID PLAY_ESCOPETA_RECARGA = 78225322U;
        static const AkUniqueID PLAY_ESCOPETA_SACAR = 1560598335U;
        static const AkUniqueID PLAY_ESCOPETA_SECO = 3608408141U;
        static const AkUniqueID PLAY_GORE_CORTE = 1413805963U;
        static const AkUniqueID PLAY_HORDA_AVISO = 981606973U;
        static const AkUniqueID PLAY_LAST_BULLET_01 = 2621760585U;
        static const AkUniqueID PLAY_LAST_BULLET_02 = 2621760586U;
        static const AkUniqueID PLAY_MACHETE_AIRE = 5871647U;
        static const AkUniqueID PLAY_MACHETE_CORTE = 2692017595U;
        static const AkUniqueID PLAY_MACHETE_EMPUJON = 4085853306U;
        static const AkUniqueID PLAY_MACHETE_SALPICADURA = 3329280605U;
        static const AkUniqueID PLAY_MENU_MUSIC = 2228153899U;
        static const AkUniqueID PLAY_MUSICA = 4237703276U;
        static const AkUniqueID PLAY_PISTOL_DRYFIRE = 834668433U;
        static const AkUniqueID PLAY_PISTOL_HITMARKER = 4108176095U;
        static const AkUniqueID PLAY_PISTOL_RELOAD_ANIMATION = 2077039894U;
        static const AkUniqueID PLAY_PISTOL_SHOT = 80894466U;
        static const AkUniqueID PLAY_PLAYER_JOG = 1965955460U;
        static const AkUniqueID PLAY_PLAYER_SPRINT = 1122778924U;
        static const AkUniqueID PLAY_UI_MENU_CLICK = 353035171U;
        static const AkUniqueID PLAY_UI_MENU_HOVER = 2880217405U;
        static const AkUniqueID PLAY_UI_MENU_START = 3531686095U;
        static const AkUniqueID STOP_MENU_MUSIC = 3945748993U;
        static const AkUniqueID STOP_MUSICA = 3034517274U;
    } // namespace EVENTS

    namespace STATES
    {
        namespace MUSICA_ESTADO
        {
            static const AkUniqueID GROUP = 3871440184U;

            namespace STATE
            {
                static const AkUniqueID ALERTA = 986855794U;
                static const AkUniqueID COMBATE = 468347874U;
                static const AkUniqueID EXPLORACION = 2902310089U;
                static const AkUniqueID NONE = 748895195U;
                static const AkUniqueID PELIGRO = 2103491393U;
            } // namespace STATE
        } // namespace MUSICA_ESTADO

        namespace MUSICA_IDENTIDAD
        {
            static const AkUniqueID GROUP = 987681300U;

            namespace STATE
            {
                static const AkUniqueID MILITAR = 2509279983U;
                static const AkUniqueID NONE = 748895195U;
                static const AkUniqueID PUEBLO = 3963095430U;
                static const AkUniqueID URBANO = 1853829386U;
            } // namespace STATE
        } // namespace MUSICA_IDENTIDAD

        namespace MUSICA_LUGAR
        {
            static const AkUniqueID GROUP = 1119737199U;

            namespace STATE
            {
                static const AkUniqueID CALLE = 561274058U;
                static const AkUniqueID ESPECIAL = 524120831U;
                static const AkUniqueID INTERIOR = 1132214669U;
                static const AkUniqueID NONE = 748895195U;
            } // namespace STATE
        } // namespace MUSICA_LUGAR

    } // namespace STATES

    namespace SWITCHES
    {
        namespace SG_ENVIRONMENT
        {
            static const AkUniqueID GROUP = 1339508341U;

            namespace SWITCH
            {
                static const AkUniqueID INSIDE = 3553349781U;
                static const AkUniqueID OUTSIDE = 438105790U;
            } // namespace SWITCH
        } // namespace SG_ENVIRONMENT

    } // namespace SWITCHES

    namespace BUSSES
    {
        static const AkUniqueID AMBIENCE = 85412153U;
        static const AkUniqueID MAIN_AUDIO_BUS = 2246998526U;
        static const AkUniqueID MUSIC = 3991942870U;
        static const AkUniqueID SFX = 393239870U;
        static const AkUniqueID UI = 1551306167U;
    } // namespace BUSSES

    namespace AUX_BUSSES
    {
        static const AkUniqueID AB_ROOM_LARGE = 521134190U;
        static const AkUniqueID AB_ROOM_MEDIUM = 260885120U;
        static const AkUniqueID AB_ROOM_SMALL = 233237770U;
        static const AkUniqueID AB_STREET = 2851550650U;
    } // namespace AUX_BUSSES

    namespace AUDIO_DEVICES
    {
        static const AkUniqueID NO_OUTPUT = 2317455096U;
        static const AkUniqueID SYSTEM = 3859886410U;
    } // namespace AUDIO_DEVICES

}// namespace AK

#endif // __WWISE_IDS_H__
