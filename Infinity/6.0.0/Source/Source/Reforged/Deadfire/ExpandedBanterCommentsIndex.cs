using System;
using System.Collections.Generic;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class ExpandedBanterComments
    {
        // Shared audited native conversation and bank identifiers with structural SHA-256 values.
        private static readonly Dictionary<Guid, Dictionary<int, string>> AuditedBanks =
            new Dictionary<Guid, Dictionary<int, string>>
            {
                { new Guid("00e41f4e-1fd5-4135-becc-357fd741346e"), new Dictionary<int, string>
                {
                    { 1, "KMf7yeO+VfCF8xHZcIcSkdcoPxFzfo7g20Ww1VFqLns=" },
                } },
                { new Guid("057cba96-c527-4e7a-9c3c-f36e066d7cd3"), new Dictionary<int, string>
                {
                    { 35, "jSIL0AlmJBTZj/QJMzT9XSTOcscntPQN2tuLhdQWomU=" },
                } },
                { new Guid("060d7e37-ddde-42c4-b291-3d55ffc15161"), new Dictionary<int, string>
                {
                    { 84, "I9jv5rquvna2poBJeVf6s6RTSujw6/ax8ofmbJLkoz4=" },
                } },
                { new Guid("10238cde-4d0c-40ec-b1db-478a883bd53a"), new Dictionary<int, string>
                {
                    { 50, "5SRN004khjICso2F5q2juy+QzrfT5dgIZnaCSwdruFU=" },
                } },
                { new Guid("113b037d-bb4e-45cc-a116-534aa1fefe68"), new Dictionary<int, string>
                {
                    { 23, "z0TMnt8+YjNiMmRL+UAhSENETZ95Ry3O3G0B7TO4tXs=" },
                } },
                { new Guid("12a5a2d8-d4e1-4669-a473-5c7c13453804"), new Dictionary<int, string>
                {
                    { 37, "0mxi+TC3OHyB4e8S2bSTMY4SE0gAgq9zjFr5rCI/yTM=" },
                    { 93, "X/6YyavGzsIktcsAOi/9ORwaPAtqmAwLB8lnfE9L0hA=" },
                    { 107, "2nb0LLx07KJsjSMd2MxZeXVtm5tTZVqFQQz+zVev4RE=" },
                } },
                { new Guid("18994b56-5740-47a7-94d4-4fa62926c288"), new Dictionary<int, string>
                {
                    { 1, "yVW95x3REgKwf+oNBGzM8twLOxbGpFhWn0wD4nbq4Xk=" },
                } },
                { new Guid("19ee8000-34bb-429a-9d87-d88c5bd22153"), new Dictionary<int, string>
                {
                    { 1, "6DN8LcZGNfT4MuZmZcG2tExIgfN+Nw1RB/j7SJymzJI=" },
                } },
                { new Guid("1ce1aad9-e475-430c-a562-121c8ae94c88"), new Dictionary<int, string>
                {
                    { 1, "lCd75gz/cWnJ8WLVnsX+wqzBjy9MdSHVe5ITlI/6jBc=" },
                } },
                { new Guid("1ffeac16-2db7-4662-bf1a-24f38ab19dd3"), new Dictionary<int, string>
                {
                    { 296, "HOoK9qlL9traAci5hbE+pnX9oJIrF7KnwwWplhlx5ZA=" },
                } },
                { new Guid("208ea992-0a45-4fab-8235-607c28b8e9bc"), new Dictionary<int, string>
                {
                    { 103, "dpIeGVyHov77tjGD7vd0o26NgE4Mwp9JNqnV94e6SuU=" },
                } },
                { new Guid("25f2be49-a60d-4ead-b6e6-f42072366680"), new Dictionary<int, string>
                {
                    { 1, "7vCtHzEDJiMe7IrHNynw1juiDozTprhzoQI1lXOw7Hg=" },
                } },
                { new Guid("2c133c9f-a2dd-471b-b7c0-6ae15d4a6c90"), new Dictionary<int, string>
                {
                    { 27, "Trz4lfOcRHAvGg2F4ljBBvjeyklBbqmf/gyyA6eXhU4=" },
                } },
                { new Guid("308d7185-e4a4-414f-9b49-1c93efc0433b"), new Dictionary<int, string>
                {
                    { 1, "yDtWjQY+8Ykl+tPHPMXfvhFGAtziCn/O0KvMC5uoXRs=" },
                } },
                { new Guid("398b28a6-c3a5-4bd1-a1ad-6b530cb74cc9"), new Dictionary<int, string>
                {
                    { 12, "YYhoFNKnA3DFOtiOd+pKxeCcFEIFOmkdmqOJJBYq2OI=" },
                    { 16, "pqyzq6a9iqOy/XVtABd6PuJCX82WI2NI3RjVuEeS7XY=" },
                } },
                { new Guid("3bea36c3-b3cf-46ad-ac9b-c6bc6c1f3529"), new Dictionary<int, string>
                {
                    { 161, "dOb9cDMI8WW1q9dCyWN37exPuZdxLkUn11Xb4aYbOxg=" },
                } },
                { new Guid("46cdfc51-cbc7-44aa-8744-f8c0f24f4645"), new Dictionary<int, string>
                {
                    { 1, "wOmcfGIb1nsEyboMO0xekIHP8XJvgK2s3RYULgAIA8Y=" },
                } },
                { new Guid("46f23023-814f-4cb3-bef4-391821df17fb"), new Dictionary<int, string>
                {
                    { 42, "OzalZUBsuoiIfkudIEC2yCsARdd0zCnWTQFRRf3Gk1s=" },
                } },
                { new Guid("4da61dd8-c4ce-4957-95d8-cedb6e23dd37"), new Dictionary<int, string>
                {
                    { 1, "fZIrjkh0ITBHcr70D67ygELh9lDO/tkP0j6pbhUhjHI=" },
                } },
                { new Guid("56a2859b-ad17-4e66-88f4-78cf6c8e3826"), new Dictionary<int, string>
                {
                    { 1, "vZqLFvLcbQQqUPXogtqDKRb46QJzMRA3o0tS3Hm5ilg=" },
                } },
                { new Guid("58aa5b94-7561-4740-b2e7-9e2dbc1f6b07"), new Dictionary<int, string>
                {
                    { 403, "AFjXpwwNG5zoBWidCUSuGYIdwpbB/J3OxCh5th93HMk=" },
                } },
                { new Guid("5992c135-4346-46c3-821d-d21bf46d5187"), new Dictionary<int, string>
                {
                    { 103, "kuk5UrcpOhw6JydV+JNWSdNvmwZIz0glRaF7rgpKFpU=" },
                } },
                { new Guid("602bc64e-c757-4f38-bcda-11771f1e173a"), new Dictionary<int, string>
                {
                    { 35, "DiMI+sUcmk62ysS7ARToG5twY7TLhNTXVRdXZVtzlyc=" },
                } },
                { new Guid("62ad132f-421a-423b-9f4c-c5dd2cd60888"), new Dictionary<int, string>
                {
                    { 162, "UDSa2EJxbRPTSpaUuA98TwBwz2ISnBrdrI8IainQONE=" },
                } },
                { new Guid("630c2aa3-d215-4303-8cce-aafdb817d552"), new Dictionary<int, string>
                {
                    { 1, "unvZtJsxstOZTq8qSNOU19GoDzMcup3sV8v8qAEnOOI=" },
                } },
                { new Guid("6ac6054f-efba-4adc-855d-96986cfc7d7e"), new Dictionary<int, string>
                {
                    { 102, "XSwEg0yphMh6BgVaXF4ZbgdxUjFGlnS59/gHhYn8kHQ=" },
                } },
                { new Guid("6d03e22f-6102-4410-9f84-74807489dac4"), new Dictionary<int, string>
                {
                    { 46, "vCWJhyWPaS8748vpmi07CjeTwmJ91BJRGPdWOFOS7h8=" },
                } },
                { new Guid("70548479-f2d8-4528-a4ab-f3e7f2f8f6df"), new Dictionary<int, string>
                {
                    { 128, "qtX4V3YKibEhC1lhOnj5Y1GvSO0jbAyX/t/5ezU4Xwk=" },
                } },
                { new Guid("73c35697-bc5f-4483-be1a-5af1a2519226"), new Dictionary<int, string>
                {
                    { 2, "zfSFlHew6+HMoGs8kS2Vs4bunxLNgIHT8jAycjHsUqc=" },
                    { 11, "hpT0b88p4Q4kkdlI6nMOXdsflyBuk+3ax9UIbATQQGk=" },
                    { 20, "y7SP46YL0pSdC7jKCacavElwGOxWNq08WKuhqLq+yV8=" },
                    { 29, "vv1J+34IE4SUBvxn8XiOcLapsQWJDhBskhP1Hq93kQ0=" },
                    { 37, "iwYiWBNOopJxH6eWjUSGWGuwwo9y06XlYt/TZHdYxK8=" },
                    { 38, "0Xix3hFUHFi//qjGrUiDdjG9KOJnzq92eyoKYKeTzdY=" },
                    { 39, "jyOxl72FCxy1Vj296ReHHKol9hAWRJpa4FkLI2NrFxc=" },
                } },
                { new Guid("73e8653c-99fe-4a57-9070-b94bf24c6e9d"), new Dictionary<int, string>
                {
                    { 17, "7Bb70P2bSTVih/t/8HFxGKI8v/UppKi6+esDo9JlbS0=" },
                } },
                { new Guid("7890e253-5950-4c65-bdad-ed09f8f3ad1b"), new Dictionary<int, string>
                {
                    { 293, "xB0WrZbBdZX3bBNOTPq7REohQHR/v7MMlYm9xO5s2Tk=" },
                } },
                { new Guid("80e0e16e-89ee-4df5-b1e3-e45ddf570ad9"), new Dictionary<int, string>
                {
                    { 435, "XO/vU+scojAA4hYMwpNY/8heFtWC6YHcTXXVmlExfnA=" },
                    { 521, "/aFB85WdBdfoGkoH06cd130J+cblgkIccW7sfOxpJK8=" },
                } },
                { new Guid("82bd2955-d6e9-4a5a-84b4-89d747fbef30"), new Dictionary<int, string>
                {
                    { 1, "/UWGaE0L/2sO75eNtP730d6eFoaWl7zgKBIkiUNtXtk=" },
                } },
                { new Guid("84cb1a97-995c-4c6c-a01c-dcff73b485d8"), new Dictionary<int, string>
                {
                    { 130, "MVjBHT8MQo+pyu8FPJFuSNjJbP2ibdMuX3sd28bukII=" },
                } },
                { new Guid("867b5df7-4daa-401b-a0f1-109383429c2f"), new Dictionary<int, string>
                {
                    { 21, "fvU1Wm7sd3PKM+4J7XXjWTXJZR6uDMlolG6vFzLa+vo=" },
                } },
                { new Guid("98a97861-a263-4042-9a10-ef34b09d9496"), new Dictionary<int, string>
                {
                    { 56, "DX/1cRYCDKNE0cr/0XgcX7lkF/iqfx68aa7TkapXJv4=" },
                    { 77, "fsVvIa8lRil+SMRgFqoXQiWVoYYN8CnPcSmPyth7jTw=" },
                } },
                { new Guid("9b169f78-0003-4832-9fbd-226c3ba0de36"), new Dictionary<int, string>
                {
                    { 45, "BT5T2NT27SqzLlAdqM263+eEshHqkZcFVsh23rJGyKs=" },
                    { 89, "CHsR1yMhk0fZy+g553qgLVGjrLljd1t7Dx58cayAkT0=" },
                } },
                { new Guid("9f2d9bf1-91a3-4cc7-847e-135249c298af"), new Dictionary<int, string>
                {
                    { 1, "f1kCIfOcpJyOsKOXcn618gMgXm45dT0uyAcDPhOaKns=" },
                } },
                { new Guid("a3e247eb-9827-4242-8862-bd6a86489506"), new Dictionary<int, string>
                {
                    { 93, "WJuuEPBCAGVL59n9D8XsLX4CK8YLBoVCWxGOGEBDTyI=" },
                } },
                { new Guid("a566c1ad-e8fd-46cb-8b96-23cb27dfe0a5"), new Dictionary<int, string>
                {
                    { 1, "W/17KHJKEwO97HZHoLfPpPnyMnpnW1Cs3EXMW23orMg=" },
                } },
                { new Guid("a7349eb9-5f71-47a9-a3e1-18c9ace449c5"), new Dictionary<int, string>
                {
                    { 64, "uc69jFkLHVasdhZ0GEcpOl8FlhjcwnU2/YyFi6Adt/Q=" },
                    { 92, "NGaxjd83iKwLFanklR6sfDqG4Ty58W8PLarLq30Bj6E=" },
                } },
                { new Guid("a935990f-afc5-499e-8e95-fe5f8ee63abf"), new Dictionary<int, string>
                {
                    { 26, "DtUEJqhuU2rGFKs9f2yITC2r5PkdRBMt+Hs7vPc3cxk=" },
                } },
                { new Guid("a990a2ba-def0-464a-b782-edad22f00ef4"), new Dictionary<int, string>
                {
                    { 7, "pL/21qs+bDhd6i0tyOyVTLxSbK3k/GWOm3aFj4ym+uQ=" },
                } },
                { new Guid("acdaf49b-94fb-4c61-bd1b-d115b1904446"), new Dictionary<int, string>
                {
                    { 68, "ISM0nD3v/G2ld4szAk1d05o48PoM4QWIoLyOmOBKfRg=" },
                } },
                { new Guid("b037fe7d-9750-4c82-afca-cc308757e6e4"), new Dictionary<int, string>
                {
                    { 132, "VYJFVIA3AH350ynR5J5bc8W4ogGS5ggJ1E7wDSm+eoE=" },
                } },
                { new Guid("b1240ab4-e701-48f4-bc46-87d626cc5caf"), new Dictionary<int, string>
                {
                    { 168, "cf//R2eOfbgPEH4d9FdGZrB9lmPxwrHvgvrzUb+keBI=" },
                } },
                { new Guid("b2efab82-7207-4eef-9d81-a4ad16cf1ea8"), new Dictionary<int, string>
                {
                    { 1, "AqQ/RD+na6dYg+m7hwdb6F34mVo4GHwMYeVMkWyP+P8=" },
                } },
                { new Guid("b59135c0-f607-40b9-87b6-d178fb7819c4"), new Dictionary<int, string>
                {
                    { 21, "c6u2+/Z5nGKZtKyzR8W0+0czMJkEb1CzwF0xWbMDSqM=" },
                    { 30, "cBA9dpUls/r5+QjyQaYbmQDII4vLs+hOzsloVRY5dvY=" },
                    { 49, "GV9vkb+B/d611G2CUHrcqr18qqHFSf9nszypUPGrVks=" },
                    { 58, "OLdT8OhgpiktPPE0E4fBeK9iHggjXKDwcwEv1l6i/cA=" },
                    { 67, "CLme6fA67lOE+97/AueBr2YXDDIml7D5j3OYk/YdC3k=" },
                    { 76, "JUYG5bN7q0FYImuvxvHSmzcJpDArYaNb797Jia5bGQc=" },
                    { 85, "2c7TkuqML3PJeluX6+fn4xHfOSWA0LLEMC8EwA5M7RA=" },
                    { 94, "aVwdGeUhZqSO3VHd7TNDpGp9gLxaTVOgSJAcKl/h9MI=" },
                    { 161, "ME934yNqDhr8AjXqdvPk2ktqAPkh4fcDsFtc2Zj13BQ=" },
                    { 171, "Law9+t12+4mVIn96aBUthAt3Ao0uaewUu26/lWoZRII=" },
                    { 179, "yCsdZmsW2PfqYZC8Mig9STyFKgRkqf3DqF707FcHx2U=" },
                    { 180, "zS0ytjQfiYmT7T7iMyfBCC4s9if5L6iXZGF93l88zBc=" },
                    { 181, "cGR3vOuSvlRhh7N67bcbR7zxKCBfKh9YZmk6NzTX6Ew=" },
                    { 183, "QkwnL+5NWgLZB3j9iFJhX8B3gjFkk1DV1OQ1odC0wPE=" },
                    { 184, "N3jKj104/AcFxtu1tGwisCn7jK6qlYvSORdAe63m3Sg=" },
                    { 185, "/oNG2gz+9dMw2meTe6vUKB5B23Yy0iK7s7ddUQxnnco=" },
                    { 186, "MeyhdIECngAzIIpVKcIdkocmBUZ1VaHllR21PXhdZE4=" },
                    { 187, "wLpzo1A4u8Qb698VlDb9cc3ZApktjLMfgFo14wFbm+8=" },
                } },
                { new Guid("b80ce951-c233-4677-8beb-25300148b12d"), new Dictionary<int, string>
                {
                    { 41, "iBVborW0T9rBWu1XQVk7dnnSAa8unLoa7HrJksAS/e8=" },
                } },
                { new Guid("b8d31c7e-6167-4bcb-a2cd-62936e09f9ec"), new Dictionary<int, string>
                {
                    { 150, "bDKkZTlj8vOuqWIFfL5Wwatn0nJrRZf6BhiB4HNaJrY=" },
                } },
                { new Guid("b971d534-8e74-4e76-8402-138e36f60765"), new Dictionary<int, string>
                {
                    { 12, "dQ0G3eiDCc2q5RXL3kF747Lrq4Q1RsEa+Z31fXu1WM4=" },
                    { 26, "Ptk6m7CUcO5vvgEdd17AHoRZG+URsiTxUjemlI4xPyQ=" },
                } },
                { new Guid("c6441b07-0999-4f55-9704-d1381e3a154f"), new Dictionary<int, string>
                {
                    { 1, "sxYQwkHOTTWDY3GPqyN1kBQ4t1Od0NucJwdEMS7+V2s=" },
                } },
                { new Guid("d01befd5-7526-4d4b-b7c3-ade6fa30e93b"), new Dictionary<int, string>
                {
                    { 25, "SaPfY5z0GSFtdWqvleDTpae+YLqt+gm1VFvAO1mfrdo=" },
                } },
                { new Guid("d04cbfbf-5d23-44b3-94bc-71c5095eeba7"), new Dictionary<int, string>
                {
                    { 1, "Hdi1nwhL05wNh7eJk4VkYAbS4CYscXUxYuvJ/wBh1G0=" },
                } },
                { new Guid("d2a4ebae-6cb7-42a7-876e-9706d4bdf1ed"), new Dictionary<int, string>
                {
                    { 1, "FmcpDk/4HOTn4m4QIqZrgiR1gipUT3jC7w+dl/AkLlc=" },
                } },
                { new Guid("d3ed9f5d-a8d9-4b05-806d-cd79cb90c12d"), new Dictionary<int, string>
                {
                    { 43, "7mAIThSdg/zyouWp8HuDXepgdmKaESsOkQykWG74GNA=" },
                    { 66, "VcufQQbDWGYwipesYGyMgE/AtanTJcw0DXQjXxyyAL8=" },
                    { 113, "Tv9OtkhfrVeO7IPWNuBOvDoQyzSqqdHHaW3199gi22o=" },
                } },
                { new Guid("d646b12a-3282-4f48-8d3e-08bb288e9bff"), new Dictionary<int, string>
                {
                    { 1, "rvsdjwqbfVTTP2OvTh4nGxV8CVoaG3skQKYZkLXwtzo=" },
                } },
                { new Guid("deb63c22-597f-409f-9294-d41106c748f9"), new Dictionary<int, string>
                {
                    { 50, "05fBu+qPQtH2GY/+xDYz2xiMmrlv5avdl6n4mX71CvA=" },
                    { 92, "SWudwhX2fJrM/rgALsyueVrcdrkBwMHWp5NA8V47Zj0=" },
                } },
                { new Guid("ea1b1d82-207b-49a0-a1d0-6113d51717a2"), new Dictionary<int, string>
                {
                    { 14, "3pqdqLkPz/Ay6Rsw+6lrzggVE6vpCrT6z7JkanJiL8k=" },
                } },
                { new Guid("ea9a4ea6-f936-40a8-8860-e60626b4fb46"), new Dictionary<int, string>
                {
                    { 1, "uk9Y4kWp3VbTnZHr9gmkTLjL+UJncx/H7oYox2yY3AM=" },
                } },
                { new Guid("ee3f1f69-6ac0-48a5-a8dd-34a8803bbdf5"), new Dictionary<int, string>
                {
                    { 356, "lsNE+NRtDovQuwdI/af8xyXJPbcZFoxs4nX1brz5o58=" },
                } },
                { new Guid("f0d13174-1170-4edf-a385-2fa469056a01"), new Dictionary<int, string>
                {
                    { 1, "s0wHRoA033QuoPLb7jvYQQPzDpMFDKeE9RuI+vnyPz0=" },
                } },
                { new Guid("f4b72a52-8510-413d-b1ee-ce5ff737c40e"), new Dictionary<int, string>
                {
                    { 1, "uk9Y4kWp3VbTnZHr9gmkTLjL+UJncx/H7oYox2yY3AM=" },
                } },
                { new Guid("f8e5922e-1e39-4d2d-8e72-b3cf41a90dcb"), new Dictionary<int, string>
                {
                    { 173, "GKnoQaAhtTtvOmlV+KDd+2u3ZREW2Cvn1NGvNN3We7Y=" },
                    { 193, "dTY6bg6UiPlvObToZQ0QhYJjet7Z9kcz/zocXXVyPMQ=" },
                } },
                { new Guid("fd78ae6c-58c9-4694-80d0-4931fc591bd2"), new Dictionary<int, string>
                {
                    { 606, "11VSWhHSXwh3pdmjQBDaHcrYUS2eZ7h5EkBX9hlxHDY=" },
                } },
            };
    }
}
