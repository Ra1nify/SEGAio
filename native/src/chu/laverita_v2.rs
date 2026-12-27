use super::{ChusanData, ChusanParser};

pub struct LaveritaV2Parser;

impl ChusanParser for LaveritaV2Parser {
    fn required_len(&self) -> usize {
        34
    }

    fn get_name(&self) -> &'static str {
        "LaveritaV2"
    }

    fn parse(&self, raw: &[u8]) -> ChusanData {
        if raw.len() < self.required_len() {
            return ChusanData::default();
        }

        let mut data = ChusanData::default();

        // Swap adjacent beam bits (0<->1, 2<->3, 4<->5)
        let mixed_beams = raw[0] & 0x3F;
        let beams = ((mixed_beams & 0xAA) >> 1) | ((mixed_beams & 0x55) << 1);
        for i in 0..6 {
            data.air[i] = ((beams >> i) & 1) != 0;
        }

        // Buttons: bit0 = test, bit1 = service. Bit2 (coin) has no
        // SEGAio protocol field and is ignored.
        let buttons = raw[1] & 3;
        data.test = (buttons & 1) != 0;
        data.service = (buttons & 2) != 0;

        // Slider is fully reversed: pressure[i] = raw[2 + 31 - i]
        for i in 0..32 {
            data.slider[i] = raw[2 + 31 - i];
        }

        data
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn laverita_v2_parse_key_fields() {
        let parser = LaveritaV2Parser;
        assert_eq!(parser.required_len(), 34);

        let mut raw = vec![0u8; 34];
        // raw[0] low6 = 0b101001; high bits 6/7 must be masked off.
        // After adjacent swap: beams bits 1, 2, 4.
        raw[0] = 0b1110_1001;
        // bit0 test, bit2 coin (ignored), bit1 service = 0.
        raw[1] = 0b0000_0101;
        for i in 0..32 {
            raw[2 + i] = (i + 1) as u8;
        }

        let data = parser.parse(&raw);
        assert!(data.test);
        assert!(!data.service);
        assert_eq!(data.air, [false, true, true, false, true, false]);
        // Full reverse: slider[i] = 32 - i for this sample.
        assert_eq!(data.slider[0], 32);
        assert_eq!(data.slider[1], 31);
        assert_eq!(data.slider[15], 17);
        assert_eq!(data.slider[30], 2);
        assert_eq!(data.slider[31], 1);
    }

    #[test]
    fn laverita_v2_service_bit() {
        let parser = LaveritaV2Parser;

        let mut raw = vec![0u8; 34];
        raw[0] = 0b0000_0001; // mixed bit0 -> beams bit1 (air[1])
        raw[1] = 0b0000_0110; // bit1 service, bit2 coin; bit0 test = 0

        let data = parser.parse(&raw);
        assert!(!data.test);
        assert!(data.service);
        assert_eq!(data.air, [false, true, false, false, false, false]);

        // Too-short input yields default (all-zero) data.
        let short = parser.parse(&raw[..33]);
        assert!(!short.test);
        assert!(!short.service);
        assert_eq!(short.slider, [0u8; 32]);
    }
}
