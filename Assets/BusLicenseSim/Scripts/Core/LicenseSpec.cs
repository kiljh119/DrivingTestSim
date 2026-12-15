using UnityEngine;

namespace BusSim
{
    public enum LicenseKind
    {
        Class1Large,   // 1종 대형 (수동 · 대형버스)
        Class1Manual,  // 1종 보통 수동 (1톤 화물트럭)
        Class1Auto,    // 1종 보통 자동 (1톤 화물트럭)
        Class2Manual,  // 2종 보통 수동 (일반형 승용차)
        Class2Auto     // 2종 보통 자동 (일반형 승용차)
    }

    public enum VehicleStyle
    {
        Bus,
        Truck,
        Sedan
    }

    /// <summary>
    /// 면허 종별 차량 제원·변속기·채점 구분.
    /// 차량 치수는 도로교통법 시행규칙 제70조 기준(1종 대형: 길이 9.45m↑ 너비 2.40m↑ 축간거리 4.80m↑ 회전반경 7.98m↑,
    /// 1종 보통: 4.65m↑ 1.69m↑ 2.49m↑ 5.20m↑, 2종 보통: 3.97m↑ 1.56m↑ 2.34m↑ 4.20m↑)을 모두 충족하도록 설정.
    /// </summary>
    public static class LicenseSpec
    {
        public static bool IsLarge(LicenseKind k) { return k == LicenseKind.Class1Large; }
        public static bool IsRegular(LicenseKind k) { return k != LicenseKind.Class1Large; }
        public static bool IsAuto(LicenseKind k) { return k == LicenseKind.Class1Auto || k == LicenseKind.Class2Auto; }

        public static VehicleStyle StyleOf(LicenseKind k)
        {
            switch (k)
            {
                case LicenseKind.Class1Large: return VehicleStyle.Bus;
                case LicenseKind.Class1Manual:
                case LicenseKind.Class1Auto: return VehicleStyle.Truck;
                default: return VehicleStyle.Sedan;
            }
        }

        public static string TabName(LicenseKind k)
        {
            switch (k)
            {
                case LicenseKind.Class1Large: return "1종 대형 (버스)";
                case LicenseKind.Class1Manual: return "1종 보통 (수동)";
                case LicenseKind.Class1Auto: return "1종 보통 (자동)";
                case LicenseKind.Class2Manual: return "2종 보통 (수동)";
                default: return "2종 보통 (자동)";
            }
        }

        public static string Title(LicenseKind k)
        {
            switch (k)
            {
                case LicenseKind.Class1Large: return "1종 대형(버스) 장내기능시험 연습";
                case LicenseKind.Class1Manual: return "1종 보통(수동·1톤 트럭) 장내기능시험 연습";
                case LicenseKind.Class1Auto: return "1종 보통(자동·1톤 트럭) 장내기능시험 연습";
                case LicenseKind.Class2Manual: return "2종 보통(수동·승용차) 장내기능시험 연습";
                default: return "2종 보통(자동·승용차) 장내기능시험 연습";
            }
        }

        public static string Subtitle(LicenseKind k)
        {
            if (k == LicenseKind.Class1Large)
                return "용인운전면허시험장의 배치와 순서 · 도로교통법 시행규칙 [별표 23·24] 규격과 채점기준\n100점 만점에 80점 이상 합격 · 수동변속 대형버스";
            string veh = StyleOf(k) == VehicleStyle.Truck ? "1톤 화물자동차" : "일반형 승용자동차";
            string tr = IsAuto(k) ? "자동변속기 (P-R-N-D)" : "수동변속기 (5단)";
            return "용인운전면허시험장의 배치와 순서 · 도로교통법 시행규칙 [별표 23·24] 규격 (운전장치 조작 · 경사로 · 교차로 · 직각주차 · 가속)\n100점 만점에 80점 이상 합격 · " + tr + " " + veh;
        }

        public static int CarNumber(LicenseKind k)
        {
            switch (k)
            {
                case LicenseKind.Class1Large: return 22;
                case LicenseKind.Class1Manual: return 11;
                case LicenseKind.Class1Auto: return 15;
                case LicenseKind.Class2Manual: return 31;
                default: return 35;
            }
        }

        public static BusSpec MakeVehicleSpec(LicenseKind k)
        {
            if (k == LicenseKind.Class1Large) return new BusSpec();

            bool auto = IsAuto(k);
            if (StyleOf(k) == VehicleStyle.Truck)
            {
                // 1톤 소형 화물트럭 (포터II 초장축 시험차 기준: 길이 5.10m, 너비 1.74m, 축간거리 2.64m, 회전반경 ~5.28m)
                return new BusSpec
                {
                    Style = VehicleStyle.Truck,
                    AutoTransmission = auto,
                    HasAirBrake = false,
                    HasExhaustBrake = false,
                    MaxGear = 5,
                    CarNo = CarNumber(k),
                    Wheelbase = 2.64f,
                    FrontOverhang = 1.16f,
                    RearOverhang = 1.30f,
                    Width = 1.74f,
                    Height = 1.97f,
                    FrontTrack = 1.48f,
                    RearTrack = 1.34f,
                    FrontTireHalf = 0.10f,
                    RearTireHalf = 0.16f,
                    TireRadius = 0.33f,
                    MaxWheelAngle = 35.5f,
                    SteeringLock = 900f,
                    Mass = 1950f,
                    Ratios = new[] { -4.1f, 0f, 4.3f, 2.35f, 1.50f, 1.0f, 0.78f, 0.68f },
                    FinalDrive = 3.9f,
                    EngineInertia = 0.45f,
                    IdleRpm = 750f,
                    MaxRpm = 4500f,
                    StallRpm = 340f,
                    MaxClutchTorque = 620f,
                    ClutchStiffness = 140f,
                    TorqueScale = 0.24f,
                    GasolineEngine = false,
                    MaxBrakeDecel = 7.8f,
                    ParkingBrakeDecel = 4.8f,
                    RollingCoef = 0.011f
                };
            }

            // 2종 보통 승용차 (시험장에서 쓰는 엑센트·프라이드급 소형 세단: 길이 4.37m, 너비 1.70m, 축간거리 2.57m)
            return new BusSpec
            {
                Style = VehicleStyle.Sedan,
                AutoTransmission = auto,
                HasAirBrake = false,
                HasExhaustBrake = false,
                MaxGear = 5,
                CarNo = CarNumber(k),
                Wheelbase = 2.57f,
                FrontOverhang = 0.83f,
                RearOverhang = 0.97f,
                Width = 1.70f,
                Height = 1.455f,
                FrontTrack = 1.49f,
                RearTrack = 1.49f,
                FrontTireHalf = 0.093f,
                RearTireHalf = 0.093f,
                TireRadius = 0.305f,
                MaxWheelAngle = 36.2f,
                SteeringLock = 900f,
                Mass = 1150f,
                Ratios = new[] { -3.6f, 0f, 3.75f, 2.15f, 1.42f, 1.03f, 0.82f, 0.70f },
                FinalDrive = 4.05f,
                EngineInertia = 0.28f,
                IdleRpm = 750f,
                MaxRpm = 5400f,
                StallRpm = 330f,
                MaxClutchTorque = 420f,
                ClutchStiffness = 105f,
                TorqueScale = 0.145f,
                GasolineEngine = true,
                MaxBrakeDecel = 8.5f,
                ParkingBrakeDecel = 5.2f,
                RollingCoef = 0.011f
            };
        }
    }
}
